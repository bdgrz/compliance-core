using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.History;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Events;
using Badger.Features.Examinations.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Examinations.Tests;

public sealed class ExaminationEngagementNativeHistoryTests
{
    [Theory]
    [InlineData("tenant")]
    [InlineData("program")]
    [InlineData("examination")]
    [InlineData("actor")]
    [InlineData("clock")]
    [InlineData("revision")]
    [InlineData("boundary")]
    [InlineData("terms")]
    public async Task ShouldRefuseValidStoredBodyGivenAnotherNativeScopeActorClockOrRevision(string field)
    {
        // Arrange
        await using var original = new ExaminationScenario();
        var rules = Rules();
        await original.SaveAsync(rules);
        var created = Assert.Single(await original.FactsAsync(rules));
        var state = await ExaminationEngagementContentReader.ReadAsync(original.Content, created, TestContext.Current.CancellationToken);
        var view = state.Engagement;
        var changed = field switch
        {
            "tenant" => view with { TenantId = Uuid.CreateVersion4() },
            "program" => view with { ProgramId = Uuid.CreateVersion4() },
            "examination" => view with { ExaminationEngagementId = Uuid.CreateVersion4() },
            "actor" => view with { ActorMemberId = Uuid.CreateVersion4() },
            "clock" => view with { UpdatedAt = view.UpdatedAt.AddTicks(1) },
            "revision" => view with { Revision = view.Revision + 1 },
            "boundary" => view with { BoundaryId = Uuid.CreateVersion4() },
            "terms" => view with { AuditFirm = " " },
            _ => throw new InvalidOperationException("Unsupported body fault.")
        };
        var invalid = await ExaminationScenario.ReplaceStateAsync(original.Content, created,
            new ExaminationEngagementState(changed, null));
        // Both hydration and raw history see this same real stored native tuple and valid immutable content hash.
        var events = new InMemoryEventStore();
        await events.AppendAsync(new ExaminationEngagement(view.TenantId, view.ProgramId, rules.Id).Stream, 0, [invalid], TestContext.Current.CancellationToken);
        await using var corrupted = new ExaminationScenario(events, original.Content);

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            await corrupted.Examinations.ReadAsync(view.TenantId, view.ProgramId, rules.Id, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
    }

    [Theory]
    [InlineData("missing", true)]
    [InlineData("stream", false)]
    [InlineData("offset", false)]
    [InlineData("unselected_payload", false)]
    public async Task ShouldRefuseUnqualifiedHistoryGivenMissingOrContradictoryHydratedPrefix(string fault, bool transient)
    {
        // Arrange
        await using var scenario = new ExaminationScenario();
        var rules = Rules();
        var initial = rules.Current!;
        for (var revision = 2; revision <= 4; revision++)
            Assert.Null(rules.Revise(rules.Revision, Terms(initial) with { AuditFirm = $"Audit firm {revision}" },
                initial.ActorMemberId, initial.ActorDisplay, initial.UpdatedAt.AddMinutes(revision)));
        await scenario.SaveAsync(rules);
        var source = await scenario.FactsAsync(rules);
        var native = await scenario.Reader.HydrateAsync(new ExaminationEngagement(initial.TenantId,
            initial.ProgramId, rules.Id), TestContext.Current.CancellationToken);
        var alternative = new AlteredEvents(scenario.Events, record => fault switch
        {
            "missing" => null,
            "stream" => record with
            {
                Stream = new EventStreamAddress(Uuid.CreateVersion4().ToString(),
                record.Stream.Area, record.Stream.Resource)
            },
            "offset" => record with { ResourceOffset = record.ResourceOffset + 1 },
            "unselected_payload" when record.Event.Metadata.EventId == source[1].Metadata.EventId => record with
            { Event = Changed((ExaminationEngagementRevised)record.Event, ((IExaminationEngagementFact)source[2]).Change) },
            _ => record
        });

        // Act
        var failure = await Record.ExceptionAsync(async () => await ExaminationEngagementHistory.ReadAsync(alternative, native, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsAssignableFrom<ImmutableContentIntegrityException>(failure);
        Assert.Equal(transient, failure is ImmutableContentUnavailableException);
    }

    [Fact]
    public async Task ShouldUseCapturedNativeAndPhysicalCutGivenLaterEngagementRevision()
    {
        // Arrange
        await using var scenario = new ExaminationScenario();
        var rules = Rules();
        await scenario.SaveAsync(rules);
        var initial = rules.Current!;
        var captured = await scenario.Reader.HydrateAsync(new ExaminationEngagement(initial.TenantId, initial.ProgramId, rules.Id), TestContext.Current.CancellationToken);
        Assert.Null(rules.Revise(1, Terms(initial) with { AuditFirm = "Later firm" }, initial.ActorMemberId,
            initial.ActorDisplay, initial.UpdatedAt.AddMinutes(1)));
        await scenario.SaveAsync(rules);

        // Act
        var prior = await ExaminationEngagementHistory.ReadAsync(scenario.Events, captured, TestContext.Current.CancellationToken);
        var current = await scenario.Examinations.ReadAsync(initial.TenantId, initial.ProgramId, rules.Id, TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(prior.Facts);
        Assert.Equal(1, captured.Revision);
        Assert.Equal(2, current.Owner.Revision);
        Assert.Equal("Later firm", current.View!.AuditFirm);
    }

    [Fact]
    public async Task ShouldPreserveExactHistoricalBaselineGivenLineageBeyondFormerInlineHistoryLimit()
    {
        // Arrange
        await using var scenario = new ExaminationScenario();
        var rules = Rules();
        var original = rules.Current!;
        var first = Uuid.CreateVersion4();
        var preview = Preview(1);
        Assert.Null(rules.FreezeBaseline(1, first, preview, "Confirmed exact sources", original.ActorMemberId,
            original.ActorDisplay, original.UpdatedAt.AddMinutes(1)));
        for (var version = 2; version <= 12; version++)
            Assert.Null(rules.AmendBaseline(rules.Revision, Uuid.CreateVersion4(), Preview(version),
                [original.BoundaryId], [], $"Amend exact source {version}", original.ActorMemberId,
                original.ActorDisplay, original.UpdatedAt.AddMinutes(version)));
        await scenario.SaveAsync(rules);
        TypeIBaselinePreview Preview(int version) => TypeIBaselinePreviewTestFactory.Create(original.TenantId,
            original.ProgramId, rules.Id, [new TypeIBaselineSourceReference("approved_boundary", original.BoundaryId,
                Uuid.CreateVersion4(), version, new string('a', 64))]);

        // Act
        var snapshot = await scenario.Examinations.ReadAsync(original.TenantId, original.ProgramId, rules.Id, TestContext.Current.CancellationToken);
        var prior = await scenario.Examinations.ReadBaselineAsync(original.TenantId, original.ProgramId, rules.Id, first, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(13, snapshot.Owner.Revision);
        Assert.Equal(12, snapshot.Baseline!.Revision);
        Assert.Equal(11, snapshot.Baseline.AmendmentDepth);
        Assert.Equal(first, prior!.TypeIBaselineId);
        Assert.Equal(1, prior.Sources[0].Revision);
        Assert.Equal(preview.ContentSha256, prior.ContentSha256);
        Assert.NotEqual(prior.TypeIBaselineId, snapshot.Baseline.TypeIBaselineId);
    }

    static ExaminationEngagementRules Rules()
    {
        var rules = new ExaminationEngagementRules(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        Assert.Null(rules.Create(new ExaminationEngagementContent("type_i", "Audit firm", new DateOnly(2026, 9, 30),
            null, ["security"], Uuid.CreateVersion4(), []), Uuid.CreateVersion4(), "Engagement lead", DateTimeOffset.UtcNow));
        return rules;
    }
    static ExaminationEngagementContent Terms(ExaminationEngagementView view) => new(view.EngagementType, view.AuditFirm,
        view.PeriodStart, view.PeriodEnd, view.TrustServicesCategories, view.BoundaryId, view.ManagementContactMemberIds);
    static ExaminationEngagementRevised Changed(ExaminationEngagementRevised original,
        Badger.Features.Proofs.Models.ImmutableContentRef content)
    {
        var changed = original with { Change = content };
        changed.AttachMetadata(original.Metadata);
        return changed;
    }
    sealed class AlteredEvents(IDomainEventReader inner, Func<DomainEventRecord, DomainEventRecord?> alter) : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(stream, fromOffset, ct))
                if (alter(record) is { } changed)
                    yield return changed;
        }
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(pattern, cursor, ct))
                if (alter(record) is { } changed)
                    yield return changed;
        }
    }
}

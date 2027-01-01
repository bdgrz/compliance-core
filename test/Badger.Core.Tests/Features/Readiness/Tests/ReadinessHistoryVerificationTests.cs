using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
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
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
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
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Events;
using Badger.Features.Readiness.Handlers;
using Badger.Features.Readiness.Queries;
using Badger.Features.Readiness.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Readiness.Tests;

public sealed class ReadinessHistoryVerificationTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("missing", true)]
    [InlineData("foreign_stream", false)]
    [InlineData("physical_gap", false)]
    [InlineData("changed_body", false)]
    public async Task ShouldVerifyExactReadinessHistoryGivenUnavailableOrContradictoryCut(string fault, bool transient)
    {
        // Arrange
        await using var provider = ReadinessTestServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var assessment = Uuid.CreateVersion4();
        await ReadinessSeed.AdoptAsync(reader, services.GetRequiredService<IAggregateExecutor>(), content,
            tenant, program, assessment, new ReadinessEvaluation([], [], [], new string('a', 64)), Now,
            Uuid.CreateVersion4(), Now);
        var captured = await reader.HydrateAsync(new ProgramReadiness(tenant, program), TestContext.Current.CancellationToken);
        var events = services.GetRequiredService<IDomainEventReader>();
        var altered = new AlteredEvents(events, record => fault switch
        {
            "missing" => null,
            "foreign_stream" => record with { Stream = new EventStreamAddress(Uuid.CreateVersion4().ToString(), record.Stream.Area, record.Stream.Resource) },
            "physical_gap" => record with { ResourceOffset = record.ResourceOffset + 1 },
            "changed_body" when record.Event is ReadinessAssessmentAdopted adopted => record with { Event = Changed(adopted) },
            _ => record,
        });

        // Act
        var failure = await Record.ExceptionAsync(async () => await ReadinessHistory.ReadAsync(altered, captured, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsAssignableFrom<ImmutableContentIntegrityException>(failure);
        Assert.Equal(transient, failure is ImmutableContentUnavailableException);

        static ReadinessAssessmentAdopted Changed(ReadinessAssessmentAdopted original)
        {
            var changed = original with { SourceProofs = original.Intent };
            changed.AttachMetadata(original.Metadata);
            return changed;
        }
    }

    [Fact]
    public async Task ShouldReadOriginalCutAndReplayHistoricalCompletionGivenLaterAssessment()
    {
        // Arrange
        await using var provider = ReadinessTestServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var executor = services.GetRequiredService<IAggregateExecutor>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var events = services.GetRequiredService<IDomainEventReader>();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();
        var oldAssessment = Uuid.CreateVersion4();
        var newAssessment = Uuid.CreateVersion4();
        var evaluation = new ReadinessEvaluation([], [], [], new string('a', 64));
        await ReadinessSeed.AdoptAsync(reader, executor, content, tenant, program, oldAssessment, evaluation, Now, member, Now);
        var root = await ReadinessSeed.DecideAsync(reader, executor, content, tenant, program, oldAssessment,
            ReadinessDecisionKind.TypeIEntry, ProgramReadiness.Defer, "Review again.", member, Now);
        var captured = await reader.HydrateAsync(new ProgramReadiness(tenant, program, root), TestContext.Current.CancellationToken);
        var admission = Assert.IsType<TypeIEntryDecisionAccepted>(captured.AcceptedDecision(root));
        var terminal = Assert.IsType<TypeIEntryDecisionRecorded>(captured.TerminalDecision(root));
        var command = new CompleteTypeIEntryDecision(terminal.Operation.LogicalId,
            NativeFactReference.Of(captured.Stream, admission), captured.Stream, root, admission.Generation,
            null, admission.Intent, program, oldAssessment, terminal.DecisionProofs);
        await ReadinessSeed.AdoptAsync(reader, executor, content, tenant, program, newAssessment, evaluation, Now, member, Now.AddMinutes(1));
        var before = await reader.HydrateAsync(new ProgramReadiness(tenant, program), TestContext.Current.CancellationToken);

        // Act
        var history = await ReadinessHistory.ReadAsync(events, captured, TestContext.Current.CancellationToken);
        var replayed = await ReadinessProcesses.SendReceiverAsync(provider, command);
        var after = await reader.HydrateAsync(new ProgramReadiness(tenant, program, terminal.Operation.LogicalId, root), TestContext.Current.CancellationToken);
        var composed = await services.GetRequiredService<ReadinessReader>().ReadViewAsync(tenant, program, oldAssessment, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(captured.Version, (ulong)history.Count);
        Assert.Equal(terminal.Metadata.EventId, history[^1].Metadata.EventId);
        Assert.Equal(NativeFactReference.Of(captured.Stream, terminal), Assert.IsType<ReceiverOutcome.Replayed>(replayed.Value).Fact);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Equal(newAssessment, after.LatestAssessmentId);
        Assert.Equal(root, composed!.TypeIEntryDecision!.DecisionId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldClassifyMissingAndCorruptContentGivenReadinessQuery(bool unavailable)
    {
        // Arrange
        await using var provider = ReadinessTestServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var assessment = Uuid.CreateVersion4();
        await ReadinessSeed.AdoptAsync(reader, services.GetRequiredService<IAggregateExecutor>(), content,
            tenant, program, assessment, new ReadinessEvaluation([], [], [], new string('a', 64)), Now,
            Uuid.CreateVersion4(), Now);
        var readiness = new ReadinessReader(reader, new FaultingContent(content, unavailable),
            services.GetRequiredService<IDomainEventReader>());
        var handler = new GetReadinessAssessmentHandler(readiness);

        // Act
        var result = await handler.HandleAsync(new RequestContext<GetReadinessAssessment>(
            new GetReadinessAssessment(tenant, program, assessment), RequestActor.System), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
    }

    sealed class FaultingContent(IImmutableContentStore inner, bool unavailable) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);

        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => Task.FromException<ReadOnlyMemory<byte>>(unavailable
                ? new ImmutableContentUnavailableException("The exact content has not arrived.")
                : new ImmutableContentIntegrityException("The exact content is corrupt."));
    }

    sealed class AlteredEvents(IDomainEventReader inner, Func<DomainEventRecord, DomainEventRecord?> alter) : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(stream, fromOffset, ct))
                if (alter(record) is { } selected)
                    yield return selected;
        }

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(pattern, cursor, ct))
                if (alter(record) is { } selected)
                    yield return selected;
        }
    }
}

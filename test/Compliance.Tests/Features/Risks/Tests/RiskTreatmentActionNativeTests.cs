using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Rules;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Processes;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Commitments.Rules;
using Bdgrz.Compliance.Features.Content.Contracts;
using Bdgrz.Compliance.Features.Content.Services;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Policies.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Models;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Remediation.Rules;
using Bdgrz.Compliance.Features.Remediation.Services;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Risks.History;
using Bdgrz.Compliance.Features.Risks.Models;
using Bdgrz.Compliance.Features.Risks.Rules;
using Bdgrz.Compliance.Features.Risks.Services;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.AdvisorCollaboration.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.AuditorRequests.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Criteria.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NamedRecords.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Processes.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Snapshots.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Tests.Features.Workforce.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AttestRecords.Commands;
using Bdgrz.Compliance.Features.Evidence.Aggregates;
using Bdgrz.Compliance.Features.Processes.Models;
using Bdgrz.Compliance.Features.Providers.Aggregates;
using Bdgrz.Compliance.Features.Risks.Aggregates;
using Bdgrz.Compliance.Features.Risks.Commands;
using Bdgrz.Compliance.Features.Risks.Events;
using Bdgrz.Compliance.Features.Risks.Readers;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Features.Risks.Tests;

public sealed class RiskTreatmentActionNativeTests
{
    [Fact]
    public async Task ShouldRecoverSelectedHistoricalReviewGivenManyLaterRejectedSubmissions()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var worker = await fixture.SeedMemberAsync();
        var added = await fixture.Scenario(fixture.AssessorUserId).When(fixture.AddAction(worker, [], 0)).ExpectSuccess();
        var at = DateTimeOffset.UtcNow;
        var submitter = RbacIds.Member(fixture.TenantId, fixture.AssessorUserId);
        var reviewer = ActorReference.ForMember(RbacIds.Member(fixture.TenantId, fixture.ApproverUserId), "Approver");
        for (var index = 0; index < 24; index++)
        {
            await RiskSeeds.SubmitActionAsync(provider, fixture.TenantId, fixture.ProgramId, fixture.RiskId,
                added.Value.ActionId, Uuid.CreateVersion4(), $"Submission {index}", [Uuid.CreateVersion4()], submitter,
                ActorReference.ForMember(submitter, "Assessor"), at.AddMinutes(index * 2));
            await RiskSeeds.ReviewActionAsync(provider, fixture.TenantId, fixture.ProgramId, fixture.RiskId,
                added.Value.ActionId, RiskStates.Reject, "Additional evidence needed.", reviewer, at.AddMinutes(index * 2 + 1));
        }
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var events = services.GetRequiredService<IDomainEventReader>();
        var current = await fixture.ActionAsync(added.Value.ActionId);
        var facts = await RiskTreatmentActionHistory.ReadAsync(events, current, TestContext.Current.CancellationToken);
        var accepted = facts.OfType<RiskTreatmentActionCompletionReviewAccepted>().First();
        var originalTerminal = facts.OfType<RiskTreatmentActionCompletionReviewed>().First();
        var root = accepted.Operation.RootOperationId;

        // Act
        var selected = await reader.HydrateAsync(new RiskTreatmentAction(fixture.TenantId, fixture.ProgramId,
            fixture.RiskId, added.Value.ActionId, originalTerminal.Operation.LogicalId, root), TestContext.Current.CancellationToken);
        var verified = await services.GetRequiredService<RiskActionReviewVerifier>().VerifyAcceptedAsync(
            NativeFactReference.Of(selected.Stream, accepted), accepted.Intent, root, originalTerminal.Operation.LogicalId,
            CancellationToken.None);
        var view = await services.GetRequiredService<RiskGovernanceReader>().ComposeActionAsync(fixture.TenantId, selected, TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(verified.Error);
        Assert.Equal(73, selected.Revision);
        Assert.Equal(73, facts.Count);
        Assert.Equal(24, view!.Completions.Count);
        Assert.All(view.Completions, completion => Assert.Equal(RiskStates.Reject, completion.ReviewOutcome));
        Assert.Equal(RiskStates.ActionOpen, selected.Status);
        Assert.Equal(accepted, selected.AcceptedReview(root));
        Assert.Equal(originalTerminal, selected.TerminalReview(root));
        Assert.Equal(1, selected.AcceptedReview(root)!.Generation);
        Assert.Equal(view.Completions[0].SubmissionId, selected.SubmissionForReview(root)!.SubmissionId);
        Assert.Equal(NativeAcceptanceDecision.Replayed,
            selected.Acceptance.Decide(AcceptedOperationBinding.Of(originalTerminal.Operation)));
        Assert.Null(current.AcceptedReview(root));
        Assert.Null(current.TerminalReview(root));
        Assert.All(typeof(RiskTreatmentAction).GetFields(
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly), field =>
            Assert.False(field.GetValue(selected) is ICollection { Count: > 2 }, field.Name));
    }

    [Theory]
    [InlineData("missing", true)]
    [InlineData("foreign_stream", false)]
    [InlineData("physical_gap", false)]
    [InlineData("changed_body", false)]
    public async Task ShouldClassifyActionHistoryFailureGivenMissingOrContradictoryNativeCut(string fault, bool transient)
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var worker = await fixture.SeedMemberAsync();
        var added = await fixture.Scenario(fixture.AssessorUserId).When(fixture.AddAction(worker, [], 0)).ExpectSuccess();
        var owner = await fixture.ActionAsync(added.Value.ActionId);
        var events = provider.GetRequiredService<IDomainEventReader>();
        var changed = new AlteredEvents(events, record => fault switch
        {
            "missing" => null,
            "foreign_stream" => record with
            {
                Stream = new EventStreamAddress(Uuid.CreateVersion4().ToString(),
                record.Stream.Area, record.Stream.Resource)
            },
            "physical_gap" => record with { ResourceOffset = record.ResourceOffset + 1 },
            "changed_body" => record with { Event = ChangedBody((RiskTreatmentActionAdded)record.Event) },
            _ => record,
        });

        // Act
        var failure = await Record.ExceptionAsync(async () => await RiskTreatmentActionHistory.ReadAsync(changed, owner, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsAssignableFrom<ImmutableContentIntegrityException>(failure);
        Assert.Equal(transient, failure is ImmutableContentUnavailableException);

        static RiskTreatmentActionAdded ChangedBody(RiskTreatmentActionAdded original)
        {
            var changed = original with { RiskId = Uuid.CreateVersion4() };
            changed.AttachMetadata(original.Metadata);
            return changed;
        }
    }

    [Fact]
    public async Task ShouldRejectAnotherActionBodyGivenValidImmutableContentAndNativeReference()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var worker = await fixture.SeedMemberAsync();
        var first = await fixture.Scenario(fixture.AssessorUserId).When(fixture.AddAction(worker, [], 0)).ExpectSuccess();
        var second = await fixture.Scenario(fixture.AssessorUserId).When(fixture.AddAction(worker, [], 0)).ExpectSuccess();
        var own = await fixture.ActionAsync(first.Value.ActionId);
        var other = await fixture.ActionAsync(second.Value.ActionId);
        var altered = new RiskTreatmentAction(fixture.TenantId, fixture.ProgramId, fixture.RiskId, first.Value.ActionId);
        _ = new AggregateScenario<RiskTreatmentAction>(altered).Given(own.Added! with { ActionContent = other.Added!.ActionContent });
        await using var scope = provider.CreateAsyncScope();

        // Act
        var failure = await Record.ExceptionAsync(async () => await RiskTreatmentActionHistory.ReadInitialAsync(
            scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), altered, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.Contains("another native identity", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldReadCapturedActionCutGivenLaterCommittedRevision()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var worker = await fixture.SeedMemberAsync();
        var added = await fixture.Scenario(fixture.AssessorUserId).When(fixture.AddAction(worker, [], 0)).ExpectSuccess();
        var captured = await fixture.ActionAsync(added.Value.ActionId);
        await fixture.Scenario(fixture.AssessorUserId).When(new ReviseRiskTreatmentAction(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.RiskId, added.Value.ActionId, 1, "Later content", "Later target",
            "Later evidence", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60), worker.MemberId, []), TestContext.Current.CancellationToken).ExpectSuccess();
        await using var scope = provider.CreateAsyncScope();

        // Act
        var facts = await RiskTreatmentActionHistory.ReadAsync(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), captured, TestContext.Current.CancellationToken);
        var view = await scope.ServiceProvider.GetRequiredService<RiskGovernanceReader>().ComposeActionAsync(fixture.TenantId, captured, TestContext.Current.CancellationToken);
        var current = Assert.Single((await fixture.GovernanceAsync()).TreatmentActions);

        // Assert
        Assert.Single(facts);
        Assert.Equal(1, view!.Revision);
        Assert.NotEqual(current.Title, view.Title);
        Assert.Equal("Later content", current.Title);
    }

    [Fact]
    public async Task ShouldReplayCompletedReceiverBeforeReleasedEvidenceGivenLaterSubmission()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var worker = await fixture.SeedMemberAsync();
        var evidence = await fixture.SeedEvidenceAsync(true, worker);
        var added = await fixture.Scenario(fixture.AssessorUserId).When(fixture.AddAction(worker, [evidence], 0)).ExpectSuccess();
        var first = await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.AssessorUserId,
            fixture.Submit(added.Value.ActionId, 1, [evidence]));
        await fixture.AssignReviewAsync(first.Value.SubmissionId);
        var request = fixture.ReviewAction(added.Value.ActionId, 2, "reject");
        await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.ApproverUserId, request);
        await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.AssessorUserId,
            fixture.Submit(added.Value.ActionId, 4, [evidence]));
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var owner = await services.GetRequiredService<IAggregateReader>().HydrateAsync(new RiskTreatmentAction(
            fixture.TenantId, fixture.ProgramId, fixture.RiskId, request.ActionId, selectedReviewRoot: request.CommandId), TestContext.Current.CancellationToken);
        var admitted = owner.AcceptedReview(request.CommandId)!;
        var terminal = Assert.IsType<RiskTreatmentActionCompletionReviewed>(owner.TerminalReview(request.CommandId));
        var unusedProofs = await FindingContent.WriteAsync(services.GetRequiredService<IImmutableContentStore>(),
            fixture.TenantId, RiskContent.ProofsSchema, (IReadOnlyList<EvidenceUseProof>)[], CancellationToken.None);
        var command = new CompleteRiskTreatmentActionReview(terminal.Operation.LogicalId,
            NativeFactReference.Of(owner.Stream, admitted), owner.Stream, request.CommandId, admitted.Generation, null,
            admitted.Intent, request.ActionId, unusedProofs);
        var before = owner.CommittedStreamPosition;

        // Act
        var result = await services.GetRequiredService<IRequestBus>().DispatchAsync(command,
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        var after = await fixture.ActionAsync(request.ActionId);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(NativeFactReference.Of(owner.Stream, terminal), Assert.IsType<ReceiverOutcome.Replayed>(result.Value).Fact);
        Assert.Equal(before, after.CommittedStreamPosition);
        Assert.Equal(RiskStates.ActionSubmitted, after.Status);
        Assert.False((await services.GetRequiredService<IAggregateReader>().HydrateAsync(new EvidenceRequest(
            fixture.TenantId, fixture.ProgramId, evidence), TestContext.Current.CancellationToken)).Uses.HasActiveUse);
    }

    [Fact]
    public async Task ShouldKeepNativeActionCutGivenIndependentAuditSession()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var worker = await fixture.SeedMemberAsync();
        var request = fixture.AddAction(worker, [], 0);
        var auditId = Uuid.CreateVersion4();
        var auditStream = new EventStreamAddress(fixture.TenantId.ToString(), "audit-sessions", auditId.ToString());
        DomainEvent audit = new ActionHistoryAudit();
        audit.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), auditId, 0, DateTimeOffset.UtcNow, IsAudit: true));
        await provider.GetRequiredService<IEventStore>().AppendAsync(auditStream, 0, [audit], TestContext.Current.CancellationToken);
        await fixture.Scenario(fixture.AssessorUserId).When(request, TestContext.Current.CancellationToken).ExpectSuccess();
        var owner = await fixture.ActionAsync(request.ActionId);

        // Act
        var facts = await RiskTreatmentActionHistory.ReadAsync(provider.GetRequiredService<IDomainEventReader>(), owner, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1UL, owner.CommittedStreamPosition);
        Assert.Equal(1UL, owner.Version);
        Assert.Equal(1, owner.Revision);
        Assert.Equal(owner.Added!.Metadata.EventId, Assert.Single(facts).Metadata.EventId);
    }

    sealed record ActionHistoryAudit : DomainEvent;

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

using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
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
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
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
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Operations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Tests.Features.AdvisorCollaboration.Tests;

public sealed class FitzAdvisorFeedbackWorkItemDirectoryTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    static readonly ActorReference Manager = ActorReference.ForMember(Uuid.CreateVersion4(), "Compliance Lead");

    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Assigned Advisor");

    static async Task<AdvisorFeedbackRecorded> Recorded(IImmutableContentStore content, Uuid tenantId,
        Uuid programId, Uuid handoffId, Uuid feedbackId, AdvisorRecordVersion source, string kind, string body,
        ulong version = 1) => WithMetadata(
        await AdvisorEvents.Recorded(content, tenantId, programId, handoffId, feedbackId, source, kind, body, Author, Now.AddMinutes(2)),
        tenantId, programId, handoffId, feedbackId, version);

    [Fact]
    public async Task ShouldMoveAttributedFeedbackWorkFromResponseToResolutionGivenOrderedEvents()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var handoffId = Uuid.CreateVersion4();
        var feedbackId = Uuid.CreateVersion4();
        var source = new AdvisorRecordVersion(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var feedback = await Recorded(content, tenantId, programId, handoffId, feedbackId, source, "change_request",
            "Clarify ownership.");
        var directory = new FitzAdvisorFeedbackWorkItemDirectory(new InMemoryKvClient(), content);

        // Act
        await ApplyAsync(directory, tenantId, feedback);
        var recorded = await directory.LoadProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);
        var respondedEvent = WithMetadata(await AdvisorEvents.Responded(content, tenantId, programId, handoffId, feedbackId,
            "We updated the control draft.", Manager, Now.AddMinutes(3)), tenantId, programId, handoffId, feedbackId, 2);
        await ApplyAsync(directory, tenantId, respondedEvent);
        var responded = await directory.LoadProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);
        var resolvedEvent = WithMetadata(AdvisorEvents.Resolved(tenantId, programId, handoffId, feedbackId, Manager,
            Now.AddMinutes(4)), tenantId, programId, handoffId, feedbackId, 3);
        await ApplyAsync(directory, tenantId, resolvedEvent);
        var resolved = await directory.LoadProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);

        // Assert
        var candidate = Assert.Single(recorded.Value);
        Assert.Equal(WorkSource.AdvisorFeedback, candidate.Kind);
        Assert.Equal(WorkCandidate.IdFor(AdvisorFeedbackThread.IdentityOf(tenantId, programId, handoffId, feedbackId),
            WorkSource.AdvisorFeedback), candidate.WorkItemId);
        Assert.Equal(feedbackId, candidate.SourceId);
        Assert.Equal("Assigned Advisor: Clarify ownership.", candidate.Reason);
        Assert.Equal(new OperatingHolder(OperatingAuthority.ProgramManagerHolder, programId), candidate.Responsible);
        Assert.Equal("respond_to_feedback", candidate.NextAction);
        Assert.Contains($"/feedback/{feedbackId}/responses", candidate.ActionPath, StringComparison.Ordinal);
        var responseCandidate = Assert.Single(responded.Value);
        Assert.Equal("resolve_feedback", responseCandidate.NextAction);
        Assert.Contains($"/feedback/{feedbackId}/resolutions", responseCandidate.ActionPath, StringComparison.Ordinal);
        Assert.Empty(resolved.Value);
    }

    [Fact]
    public async Task ShouldExcludeValidationFromActionableWorkGivenFeedbackKinds()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var handoffId = Uuid.CreateVersion4();
        var source = new AdvisorRecordVersion(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var directory = new FitzAdvisorFeedbackWorkItemDirectory(new InMemoryKvClient(), content);

        // Act
        await ApplyAsync(directory, tenantId,
            await Recorded(content, tenantId, programId, handoffId, Uuid.CreateVersion4(), source, "comment", "Clarify ownership."),
            await Recorded(content, tenantId, programId, handoffId, Uuid.CreateVersion4(), source, "validated",
                "The control is well designed."));
        var page = await directory.LoadProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);

        // Assert
        var candidate = Assert.Single(page.Value);
        Assert.Equal("advisor_feedback", candidate.Kind);
        Assert.Contains("Clarify ownership.", candidate.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldRetainCorrectedActionableFeedbackGivenLaterCorrection()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var handoffId = Uuid.CreateVersion4();
        var feedbackId = Uuid.CreateVersion4();
        var source = new AdvisorRecordVersion(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var directory = new FitzAdvisorFeedbackWorkItemDirectory(new InMemoryKvClient(), content);

        // Act
        await ApplyAsync(directory, tenantId,
            await Recorded(content, tenantId, programId, handoffId, feedbackId, source, "change_request", "Clarify ownership."),
            WithMetadata(await AdvisorEvents.Corrected(content, tenantId, programId, handoffId, feedbackId,
                "Clarify the control owner.", "The first wording was unclear.", Author, Now.AddMinutes(3)),
                tenantId, programId, handoffId, feedbackId, 2));
        var work = await directory.LoadProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);

        // Assert
        var candidate = Assert.Single(work.Value);
        Assert.Contains("Clarify the control owner.", candidate.Reason, StringComparison.Ordinal);
        Assert.Equal("respond_to_feedback", candidate.NextAction);
    }

    [Fact]
    public async Task ShouldIgnoreExactReplayAndRejectConflictingReplayGivenProjectedFeedback()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var handoffId = Uuid.CreateVersion4();
        var feedbackId = Uuid.CreateVersion4();
        var source = new AdvisorRecordVersion(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var directory = new FitzAdvisorFeedbackWorkItemDirectory(new InMemoryKvClient(), content);
        var feedback = await Recorded(content, tenantId, programId, handoffId, feedbackId, source, "comment", "Clarify ownership.");
        await ApplyAsync(directory, tenantId, feedback);

        // Act
        await ApplyAsync(directory, tenantId, feedback);
        var conflictingReplay = await Recorded(content, tenantId, programId, handoffId, feedbackId, source, "comment",
            "Different event at the same revision.");
        await Assert.ThrowsAsync<InvalidOperationException>(() => ApplyAsync(directory, tenantId, conflictingReplay));
        var work = await directory.LoadProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);

        // Assert
        var candidate = Assert.Single(work.Value);
        Assert.Contains("Clarify ownership.", candidate.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("Different event", candidate.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldRejectForeignTenantEventGivenTenantScopedProjectionBatch()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var foreignTenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var handoffId = Uuid.CreateVersion4();
        var feedbackId = Uuid.CreateVersion4();
        var source = new AdvisorRecordVersion(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var foreign = await Recorded(content, foreignTenantId, programId, handoffId, feedbackId, source, "comment", "Foreign.");
        var directory = new FitzAdvisorFeedbackWorkItemDirectory(new InMemoryKvClient(), content);
        var identity = new CheckpointIdentity(FitzAdvisorFeedbackWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), AdvisorFeedbackThread.Area));

        // Act
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => directory.ApplyAsync(foreign, TestContext.Current.CancellationToken).AsTask());
    }

    [Fact]
    public async Task ShouldRejectFollowUpFromAnotherProgramGivenThreadProjectionState()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var otherProgramId = Uuid.CreateVersion4();
        var handoffId = Uuid.CreateVersion4();
        var feedbackId = Uuid.CreateVersion4();
        var source = new AdvisorRecordVersion(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var directory = new FitzAdvisorFeedbackWorkItemDirectory(new InMemoryKvClient(), content);
        await ApplyAsync(directory, tenantId,
            await Recorded(content, tenantId, programId, handoffId, feedbackId, source, "change_request", "Clarify ownership."));
        var identity = new CheckpointIdentity(FitzAdvisorFeedbackWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), AdvisorFeedbackThread.Area));
        var foreignFollowUp = WithMetadata(await AdvisorEvents.Responded(content, tenantId, otherProgramId, handoffId, feedbackId,
            "Update.", Manager, Now.AddMinutes(3)), tenantId, programId, handoffId, feedbackId, 2);

        // Act
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => directory.ApplyAsync(foreignFollowUp, TestContext.Current.CancellationToken).AsTask());
    }

    static async Task ApplyAsync(FitzAdvisorFeedbackWorkItemDirectory directory, Uuid tenantId,
        params DomainEvent[] events)
    {
        var identity = new CheckpointIdentity(FitzAdvisorFeedbackWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), AdvisorFeedbackThread.Area));
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start));
        foreach (var domainEvent in events)
            await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }

    static T WithMetadata<T>(T domainEvent, Uuid tenantId, Uuid programId, Uuid handoffId, Uuid feedbackId,
        ulong version) where T : DomainEvent
    {
        domainEvent.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(),
            AdvisorFeedbackThread.IdentityOf(tenantId, programId, handoffId, feedbackId), version, Now));
        return domainEvent;
    }
}

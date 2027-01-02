using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.Exports.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Readers;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Readers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Tests;
using Badger.Features.Boundaries.Readers;
namespace Badger.Tests.Features.Work.Tests;

public sealed class FitzControlOccurrenceWorkItemDirectoryTests
{
    [Fact]
    public async Task ShouldReturnNoOccurrenceWorkGivenInitialPendingPlan()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.ProposeAsync(0);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Act
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, today,
            today.AddDays(30), null, CancellationToken.None);

        // Assert
        Assert.True(work.IsSuccess);
        Assert.Empty(work.Value);
    }

    [Fact]
    public async Task ShouldMatchLedgerAfterReassigningOpenEventDrivenOccurrenceGivenReplacementPlan()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var cadence = new ControlCadence("ad_hoc", DueWithinDays: 10);
        await fixture.PlanAsync(cadence: cadence);
        var opened = await fixture.AsAsync(fixture.OwnerUserId, fixture.Open("Quarterly access review", fixture.Today));
        var replacementOwner = new OperatingHolder(OperatingAuthority.MemberHolder,
            fixture.BackupMemberId);
        await fixture.PlanAsync(owner: replacementOwner, cadence: cadence,
            effectiveFrom: fixture.Today);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var sourceReader = sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var horizon = today.AddDays(30);
        var ledgerWork = await WorkSource.LoadAsync(sourceReader, sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), null, sourceScope.ServiceProvider.GetRequiredService<Badger.Features.Risks.Readers.RiskGovernanceReader>(), sourceScope.ServiceProvider.GetRequiredService<Badger.Features.Evidence.Readers.EvidenceRequestReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlOperationsReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlMappingReader>(), sourceScope.ServiceProvider.GetRequiredService<ApplicabilityReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlEvaluationReader>(), fixture.TenantId, fixture.ProgramId, today, horizon, now, null, fixture.Boundaries, new HashSet<string>(StringComparer.Ordinal), CancellationToken.None, sourceScope.ServiceProvider.GetRequiredService<BoundaryReader>());
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);

        // Act
        var projectedWork = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            today, horizon, null, CancellationToken.None);

        // Assert
        Assert.True(ledgerWork.IsSuccess);
        Assert.True(projectedWork.IsSuccess);
        AssertEquivalentCandidates(ledgerWork.Value.Where(IsOccurrenceWork).ToArray(),
            projectedWork.Value);
        var candidate = Assert.Single(projectedWork.Value,
            item => item.Kind == WorkSource.ControlOccurrence && item.SourceId == opened.OccurrenceId);
        Assert.Equal(replacementOwner, candidate.Responsible);
    }

    [Fact]
    public async Task ShouldMatchLedgerOccurrenceCandidatesGivenApprovedPlanAndHorizon()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var horizon = today.AddDays(30);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var sourceReader = sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var ledgerWork = await WorkSource.LoadAsync(sourceReader, sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), null, sourceScope.ServiceProvider.GetRequiredService<Badger.Features.Risks.Readers.RiskGovernanceReader>(), sourceScope.ServiceProvider.GetRequiredService<Badger.Features.Evidence.Readers.EvidenceRequestReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlOperationsReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlMappingReader>(), sourceScope.ServiceProvider.GetRequiredService<ApplicabilityReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlEvaluationReader>(), fixture.TenantId, fixture.ProgramId, today, horizon, now, null, fixture.Boundaries, new HashSet<string>(StringComparer.Ordinal), CancellationToken.None, sourceScope.ServiceProvider.GetRequiredService<BoundaryReader>());
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);

        // Act
        var projectedWork = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            today, horizon, null, CancellationToken.None);

        // Assert
        Assert.True(ledgerWork.IsSuccess);
        Assert.True(projectedWork.IsSuccess);
        AssertEquivalentCandidates(ledgerWork.Value.Where(IsOccurrenceWork).ToArray(),
            projectedWork.Value);
    }

    [Fact]
    public async Task ShouldMatchLedgerAcrossRecurringPlanHistoryGivenReplacementCadence()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var replacementCadence = new ControlCadence("recurring", "quarterly",
            fixture.Today.AddMonths(1), 8);
        await fixture.PlanAsync(cadence: replacementCadence, effectiveFrom: fixture.Today);
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var horizon = today.AddDays(120);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var sourceReader = sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var ledgerWork = await WorkSource.LoadAsync(sourceReader, sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), null, sourceScope.ServiceProvider.GetRequiredService<Badger.Features.Risks.Readers.RiskGovernanceReader>(), sourceScope.ServiceProvider.GetRequiredService<Badger.Features.Evidence.Readers.EvidenceRequestReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlOperationsReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlMappingReader>(), sourceScope.ServiceProvider.GetRequiredService<ApplicabilityReader>(), sourceScope.ServiceProvider.GetRequiredService<ControlEvaluationReader>(), fixture.TenantId, fixture.ProgramId, today, horizon, now, null, fixture.Boundaries, new HashSet<string>(StringComparer.Ordinal), CancellationToken.None, sourceScope.ServiceProvider.GetRequiredService<BoundaryReader>());
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);

        // Act
        var projectedWork = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            today, horizon, null, CancellationToken.None);

        // Assert
        Assert.True(ledgerWork.IsSuccess);
        Assert.True(projectedWork.IsSuccess);
        AssertEquivalentCandidates(ledgerWork.Value.Where(IsOccurrenceWork).ToArray(),
            projectedWork.Value);
        Assert.Contains(projectedWork.Value, item => item.Kind == WorkSource.ControlOccurrence &&
            item.DueOn > fixture.Today.AddDays(20));
    }

    [Fact]
    public async Task ShouldProjectPendingReviewAndReturnedOccurrenceGivenAttestationAndDecision()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.PlanAsync();
        var occurrence = (await fixture.OccurrencesAsync())
            .First(item => item.PeriodStart <= fixture.Today);
        var attested = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(occurrence));
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var sourceReader = sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var horizon = today.AddDays(30);

        // Act
        var submitted = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            today, horizon, null, CancellationToken.None);
        await fixture.AsAsync(fixture.ReviewerUserId, fixture.Review(attested, "returned"));
        await CatchUpAsync(fixture, directory);
        var returned = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            today, horizon, null, CancellationToken.None);

        // Assert
        Assert.True(submitted.IsSuccess);
        var review = Assert.Single(submitted.Value,
            item => item.Kind == WorkSource.OccurrenceReview);
        Assert.Equal(occurrence.OccurrenceId, review.SourceId);
        Assert.Equal("review", review.NextAction);
        Assert.Equal($"/v1/controls/{fixture.ControlId}/occurrences/{occurrence.OccurrenceId}/reviews",
            review.ActionPath);
        Assert.Equal(new OperatingHolder(OperatingAuthority.MemberHolder,
            plan.ReviewerMemberId), review.Responsible);
        Assert.Contains(fixture.OwnerMemberId, review.Excluded);
        Assert.True(returned.IsSuccess);
        Assert.DoesNotContain(returned.Value,
            item => item.Kind == WorkSource.OccurrenceReview &&
                    item.SourceId == occurrence.OccurrenceId);
        var returnedOccurrence = Assert.Single(returned.Value,
            item => item.Kind == WorkSource.ControlOccurrence &&
                    item.SourceId == occurrence.OccurrenceId);
        Assert.Equal("attest", returnedOccurrence.NextAction);
        Assert.Equal(occurrence.DueOn, returnedOccurrence.DueOn);
    }

    [Fact]
    public async Task ShouldKeepReviewWorkGivenDeferredDecision()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.PlanAsync();
        var occurrence = (await fixture.OccurrencesAsync())
            .First(item => item.PeriodStart <= fixture.Today);
        var attested = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(occurrence));
        var deferred = await fixture.AsAsync(fixture.ReviewerUserId,
            fixture.Review(attested, "deferred"));
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var sourceReader = sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Act
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, today,
            today.AddDays(30), null, CancellationToken.None);

        // Assert
        Assert.Equal("deferred", deferred.State);
        Assert.True(work.IsSuccess);
        var review = Assert.Single(work.Value, item =>
            item.Kind == WorkSource.OccurrenceReview && item.SourceId == occurrence.OccurrenceId);
        Assert.Equal(new OperatingHolder(OperatingAuthority.MemberHolder,
            plan.ReviewerMemberId), review.Responsible);
        Assert.Contains(fixture.OwnerMemberId, review.Excluded);
    }

    [Fact]
    public async Task ShouldProjectLatestCorrectionAsPendingReviewGivenReturnedAttestation()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.PlanAsync(backup: new OperatingHolder(
            OperatingAuthority.MemberHolder, fixture.BackupMemberId));
        var occurrence = (await fixture.OccurrencesAsync("missed"))[0];
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(occurrence));
        var returned = await fixture.AsAsync(fixture.ReviewerUserId,
            fixture.Review(submitted, "returned"));
        var corrected = await fixture.AsAsync(fixture.BackupUserId,
            new CorrectControlAttestation(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.ControlId,
                returned.OccurrenceId, returned.Revision, "complete",
                DateTimeOffset.UtcNow.AddMinutes(-1), null, null, "Correction recorded.", null,
                OperationsFixture.FullSupport, "Included the missing support."));
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var sourceReader = sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(), sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Act
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, today,
            today.AddDays(30), null, CancellationToken.None);

        // Assert
        Assert.Equal(2, corrected.Attestations.Count);
        Assert.Equal(corrected.Attestations[0].AttestationId,
            corrected.Attestations[1].SupersedesAttestationId);
        Assert.True(work.IsSuccess);
        var review = Assert.Single(work.Value, item =>
            item.Kind == WorkSource.OccurrenceReview && item.SourceId == occurrence.OccurrenceId);
        Assert.Equal(plan.ReviewerMemberId, review.Responsible.Id);
        Assert.Equal(corrected.Attestations[^1].RecordedAt, review.CreatedAt);
        Assert.Contains(fixture.BackupMemberId, review.Excluded);
        Assert.DoesNotContain(fixture.OwnerMemberId, review.Excluded);
    }

    [Fact]
    public async Task ShouldKeepProjectingGivenProposalReplacesPendingPlan()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.ProposeAsync(0);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);
        var replacement = plan with { PlanVersionId = Uuid.CreateVersion4(), Revision = plan.Revision + 1 };
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Act
        await ApplyAsync(fixture, directory, await ControlOperatingEvents.ProposedAsync(fixture.Content, replacement) with
        {
            ReplacedPlanVersionId = plan.PlanVersionId,
        });
        var pending = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, today,
            today.AddDays(30), null, TestContext.Current.CancellationToken);
        await ApplyAsync(fixture, directory, await ControlOperatingEvents.ApprovedAsync(fixture.Content, replacement,
            replacement.Revision + 1, fixture.ApproverMemberId, replacement.ProposedAt.AddMinutes(1), []));
        var approved = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, today,
            today.AddDays(30), null, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(pending.IsSuccess);
        Assert.Empty(pending.Value);
        Assert.True(approved.IsSuccess);
        Assert.NotEmpty(approved.Value);
    }

    [Fact]
    public async Task ShouldLeaveTheQueueGivenCancelledOccurrence()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(cadence: new ControlCadence("ad_hoc", DueWithinDays: 10));
        var opened = await fixture.AsAsync(fixture.OwnerUserId, fixture.Open("Quarterly access review", fixture.Today));
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var before = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, today,
            today.AddDays(30), null, TestContext.Current.CancellationToken);
        var owner = new ControlOccurrence(fixture.TenantId, fixture.ProgramId, fixture.ControlId, opened.OccurrenceId);

        // Act
        await ApplyAsync(fixture, directory, new ControlOccurrenceCancelled(fixture.TenantId, fixture.ProgramId,
            fixture.ControlId, opened.OccurrenceId, opened.Revision + 1, "Opened by mistake.",
            NativeFacts.Root(owner, Uuid.CreateVersion4(), nameof(CancelControlOccurrence), opened.Revision,
                fixture.OwnerMemberId, DateTimeOffset.UtcNow), NativeFacts.Ref(), null));
        var after = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, today,
            today.AddDays(30), null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(before.Value!, item => item.SourceId == opened.OccurrenceId);
        Assert.True(after.IsSuccess);
        Assert.DoesNotContain(after.Value, item => item.SourceId == opened.OccurrenceId);
    }

    [Fact]
    public async Task ShouldIsolateProjectedOccurrencesToTheirTenantAndProgramGivenPlan()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOccurrenceWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        await CatchUpAsync(fixture, directory);
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var horizon = today.AddDays(30);

        // Act
        var otherProgram = await directory.LoadProgramAsync(fixture.TenantId,
            Uuid.CreateVersion4(), today, horizon, null, CancellationToken.None);
        var otherTenant = await directory.LoadProgramAsync(Uuid.CreateVersion4(), fixture.ProgramId,
            today, horizon, null, CancellationToken.None);

        // Assert
        Assert.True(otherProgram.IsSuccess);
        Assert.Empty(otherProgram.Value);
        Assert.True(otherTenant.IsSuccess);
        Assert.Empty(otherTenant.Value);
    }

    static async Task ApplyAsync(OperationsFixture fixture, FitzControlOccurrenceWorkItemDirectory directory,
        DomainEvent domainEvent)
    {
        var checkpoint = await directory.LoadCheckpointAsync(fixture.TenantId);
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(
            FitzControlOccurrenceWorkItemDirectory.ProjectorName, directory.SourcePattern(fixture.TenantId)), checkpoint));
        await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(new ProjectionCheckpoint(new EventCursor("applied-" + Uuid.CreateVersion4())));
    }

    internal static async Task CatchUpAsync(OperationsFixture fixture,
        FitzControlOccurrenceWorkItemDirectory directory)
    {
        var pattern = directory.SourcePattern(fixture.TenantId);
        var checkpoint = await directory.LoadCheckpointAsync(fixture.TenantId);
        var identity = new CheckpointIdentity(FitzControlOccurrenceWorkItemDirectory.ProjectorName,
            pattern);
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            checkpoint));
        var cursor = checkpoint.Cursor;
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            if (record.Event is ControlOperatingPlanProposed or ControlOperatingPlanApproved or
                ControlOccurrenceOpened or ControlOccurrenceAttested or ControlOccurrenceReviewed or
                ControlOccurrenceCancelled)
                await directory.ApplyAsync(record.Event);
            cursor = record.NextCursor;
        }
        await batch.CommitAsync(new ProjectionCheckpoint(cursor));
    }

    static bool IsOccurrenceWork(WorkCandidate candidate) =>
        candidate.Kind is WorkSource.ControlOccurrence or WorkSource.OccurrenceReview;

    static void AssertEquivalentCandidates(WorkCandidate[] expected,
        IReadOnlyList<WorkCandidate> actual)
    {
        Assert.Equal(expected.Length, actual.Count);
        var actualById = actual.ToDictionary(static candidate => candidate.WorkItemId);
        foreach (var candidate in expected)
        {
            Assert.True(actualById.TryGetValue(candidate.WorkItemId, out var projected));
            Assert.Equal(candidate.Kind, projected!.Kind);
            Assert.Equal(candidate.SourceId, projected.SourceId);
            Assert.Equal(candidate.ControlId, projected.ControlId);
            Assert.Equal(candidate.Summary, projected.Summary);
            Assert.Equal(candidate.Reason, projected.Reason);
            Assert.Equal(candidate.DueOn, projected.DueOn);
            Assert.Equal(candidate.NextAction, projected.NextAction);
            Assert.Equal(candidate.ActionPath, projected.ActionPath);
            Assert.Equal(candidate.Responsible, projected.Responsible);
            Assert.Equal(candidate.Backup, projected.Backup);
            Assert.Equal(candidate.Excluded.OrderBy(static member => member.ToString()),
                projected.Excluded.OrderBy(static member => member.ToString()));
            Assert.Equal(candidate.CreatedAt, projected.CreatedAt);
        }
    }
}

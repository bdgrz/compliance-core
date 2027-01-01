using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Operations.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Handlers;
using Badger.Features.Remediation.Queries;
using Badger.Features.Remediation.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Evidence.Models;
using Badger.Tests;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class FindingTests
{
    [Fact]
    public async Task ShouldReturnOriginalViewGivenExactRevisionRetryAfterLaterChange()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.LeadMemberId);
        var first = new ReviseFindingAnalysis(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            finding.FindingId, 1, "First triage", "moderate", []);
        var original = await fixture.AsAsync(fixture.LeadUserId, first);
        await fixture.AsAsync(fixture.LeadUserId, first with
        {
            CommandId = Uuid.CreateVersion4(),
            ExpectedRevision = 2,
            Severity = "low",
            Analysis = "Later triage",
        });
        await ProgramManagementServices.SeedAsync(fixture.Provider, new Member(fixture.TenantId, fixture.OwnerUserId),
            member => member.Suspend(fixture.LeadMemberId, "Lead", DateTimeOffset.UtcNow, "Owner left"));
        var before = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new FindingAggregate(fixture.TenantId, fixture.ProgramId, finding.FindingId));

        // Act
        var retry = await fixture.AsAsync(fixture.LeadUserId, first);
        var after = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new FindingAggregate(fixture.TenantId, fixture.ProgramId, finding.FindingId));

        // Assert
        Assert.Equal(WireJson.Of(original), WireJson.Of(retry));
        Assert.Equal(2, retry.Revision);
        Assert.Equal(before.Version, after.Version);
    }

    [Fact]
    public async Task ShouldConflictGivenRevisionRetryWithChangedIntent()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.LeadMemberId);
        var revise = new ReviseFindingAnalysis(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            finding.FindingId, 1, "First triage", "moderate", []);
        await fixture.AsAsync(fixture.LeadUserId, revise);

        // Act
        var changed = fixture.Scenario(fixture.LeadUserId).When(revise with { Severity = "low" }, TestContext.Current.CancellationToken);

        // Assert
        await changed.ExpectFailure(RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldCloseAndReopenWithHistoryGivenVerifiedRemediation()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await RaiseWithCompletedActionAsync(fixture);

        // Act
        var closed = await fixture.CloseAsync(fixture.ApproverUserId, finding);
        var reopened = await fixture.AsAsync(fixture.LeadUserId, new ReopenFinding(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, finding.FindingId, closed.Revision, "A leaver regained access."));

        // Assert
        Assert.Equal("closed", closed.Status);
        Assert.Equal("closed", closed.ReadinessStatus);
        Assert.Equal(fixture.ApproverMemberId, closed.Closure!.CloserMemberId);
        Assert.All(closed.Closure.ResolutionEvidence, item => Assert.Equal("verified", item.Resolution));
        Assert.Equal("remediated", reopened.Status);
        Assert.Null(reopened.Closure);
        Assert.Equal(["raised", "corrective_action_added", "corrective_action_completed",
                "corrective_action_resolved", "closure_proposed", "closed", "reopened"],
            reopened.History.Select(entry => entry.Change));
    }

    [Fact]
    public async Task ShouldRejectClosureGivenAcceptanceInsteadOfRemediation()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var waiverId = await fixture.ApprovedWaiverAsync(new SeparationOfDutiesWaiverScope(
            SeparationOfDutiesRecordTypes.Finding, finding.FindingId, finding.FindingId, 1,
            SeparationOfDutiesActions.Approve), fixture.LeadMemberId);
        var accepted = await fixture.AsAsync(fixture.LeadUserId, new LinkFindingAcceptance(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, finding.FindingId, 1, "waiver", waiverId));

        // Act
        var artifact = await ProposeFindingClosureHandlerTests.ArtifactAsync(fixture, EvidenceInspectionOutcome.Clean);
        var proposal = await fixture.Scenario(fixture.LeadUserId).When(ProposeFindingClosureHandlerTests.Command(fixture, accepted, artifact), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, proposal.Error?.Kind);
        Assert.Equal("accepted", accepted.ReadinessStatus);
        Assert.Equal("active", Assert.Single(accepted.Acceptances).State);
    }

    [Fact]
    public async Task ShouldReturnToActionableStateGivenExpiredAcceptance()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var waiverId = await fixture.ApprovedWaiverAsync(new SeparationOfDutiesWaiverScope(
            SeparationOfDutiesRecordTypes.Finding, finding.FindingId, finding.FindingId, 1,
            SeparationOfDutiesActions.Approve), fixture.LeadMemberId);
        await fixture.AsAsync(fixture.LeadUserId, new LinkFindingAcceptance(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, finding.FindingId, 1, "waiver", waiverId));
        await using var scope = fixture.Provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<FindingReader>();
        var now = DateTimeOffset.UtcNow;

        // Act
        var during = await reader.ReadViewAsync(fixture.TenantId, fixture.ProgramId, finding.FindingId, now.AddDays(1), TestContext.Current.CancellationToken);
        var after = await reader.ReadViewAsync(fixture.TenantId, fixture.ProgramId, finding.FindingId, now.AddDays(31), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("accepted", during!.ReadinessStatus);
        Assert.Equal("overdue", after!.ReadinessStatus);
        Assert.Equal("expired", after.Acceptances[0].State);
    }

    [Fact]
    public async Task ShouldRejectClosureGivenOwnerVerifiesOwnRemediation()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await RaiseWithCompletedActionAsync(fixture, fixture.LeadMemberId);

        // Act
        var artifact = await ProposeFindingClosureHandlerTests.ArtifactAsync(fixture, EvidenceInspectionOutcome.Clean);
        var proposed = await fixture.AsAsync(fixture.LeadUserId,
            ProposeFindingClosureHandlerTests.Command(fixture, finding, artifact));
        await using var scope = fixture.Provider.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<ReviewFindingClosureHandler>(scope.ServiceProvider);
        var review = FindingClosureReviewHandlerTests.Review(fixture, proposed, true);
        var owner = await handler.HandleAsync(
            ProposeFindingClosureHandlerTests.Context(review, fixture.LeadUserId),
            CancellationToken.None
        );
        var performer = await handler.HandleAsync(
            ProposeFindingClosureHandlerTests.Context(
                review with { CommandId = Uuid.CreateVersion4() },
                fixture.OwnerUserId
            ),
            CancellationToken.None
        );

        // Assert
        Assert.False(owner.IsSuccess);
        Assert.False(performer.IsSuccess);
    }

    [Fact]
    public async Task ShouldRejectClosureGivenMissingResolutionEvidence()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await RaiseWithCompletedActionAsync(fixture);

        // Act
        var artifact = await ProposeFindingClosureHandlerTests.ArtifactAsync(fixture, EvidenceInspectionOutcome.Clean);
        var request = ProposeFindingClosureHandlerTests.Command(fixture, finding, artifact) with
        {
            Terms = new FindingClosureTerms([], "Verified.", "Complete."),
        };
        var result = await fixture.Scenario(fixture.OwnerUserId).When(request, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);

        // Assert
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldPreserveSourceAndOwnershipAndAttributeChangeGivenAnalysisRevision()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);

        // Act
        var revised = await fixture.AsAsync(fixture.LeadUserId, new ReviseFindingAnalysis(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, finding.FindingId, 1, "Scope widened after triage.",
            "moderate", [new FindingLink("control", fixture.ControlId.ToString())]));

        // Assert
        Assert.Equal("Terminated users kept VPN access.", revised.Source.SourceText);
        Assert.Equal("moderate", revised.Severity);
        Assert.Equal(finding.OwnerMemberId, revised.OwnerMemberId);
        Assert.Equal(finding.DueOn, revised.DueOn);
        var change = revised.History[^1];
        Assert.Equal("analysis_revised", change.Change);
        Assert.Equal(fixture.LeadMemberId.ToString(), change.Actor.Id);
        Assert.Contains("Scope widened after triage.", change.Summary, StringComparison.Ordinal);
        await fixture.Scenario(fixture.OutsiderUserId).When(new ReviseFindingAnalysis(Uuid.CreateVersion4(),
                fixture.TenantId, fixture.ProgramId, finding.FindingId, 2, "Downgrade.", "low", []), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldRejectGovernedSourceGivenUnknownRecord()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();

        await fixture.Scenario(fixture.LeadUserId)
            // Act
            .When(fixture.Raise(fixture.OwnerMemberId) with
            {
                Source = new FindingSource("readiness_gap", Uuid.CreateVersion4(),
                    Uuid.CreateVersion4().ToString(), "Unmapped criterion."),
            }, TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Validation);
        await fixture.Scenario(fixture.LeadUserId)
            .When(fixture.Raise(fixture.OwnerMemberId) with
            {
                Source = new FindingSource("control_occurrence", Uuid.CreateVersion4(), null, "Failed."),
            }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
    }

    [Fact]
    public async Task ShouldRouteCorrectiveActionToOwnerQueueGivenAssignment()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var raised = await fixture.RaiseFindingAsync(fixture.LeadMemberId);

        // Act
        var finding = await fixture.AddActionAsync(raised, fixture.OwnerMemberId, fixture.Today.AddDays(-1),
            "Remove stale VPN accounts.");

        // Assert
        var work = await fixture.AsAsync(fixture.OwnerUserId, new ListMyControlWork(fixture.TenantId, fixture.ProgramId));
        var item = Assert.Single(work.Items);
        Assert.Equal("corrective_action", item.Kind);
        Assert.Equal(finding.FindingId, item.FindingId);
        Assert.Equal("high", item.Materiality);
        Assert.True(item.Overdue);
        var action = Assert.Single(finding.CorrectiveActions);
        Assert.Equal(1, action.Revision);
        await fixture.Scenario(fixture.OutsiderUserId).When(new CompleteCorrectiveAction(Uuid.CreateVersion4(),
                fixture.TenantId, fixture.ProgramId, finding.FindingId, 1, action.ActionId, "Done.",
                [new EvidenceReference(null, "record", "VPN-EXPORT")]), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldListByReadinessStatusGivenMixedFindings()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.RaiseFindingAsync(fixture.OwnerMemberId, fixture.Today.AddDays(-3));
        await RaiseWithCompletedActionAsync(fixture);

        // Act
        var overdue = await fixture.AsAsync(fixture.OutsiderUserId, new ListFindings(fixture.TenantId,
            fixture.ProgramId, "overdue"));
        var remediated = await fixture.AsAsync(fixture.OutsiderUserId, new ListFindings(fixture.TenantId,
            fixture.ProgramId, "remediated"));

        // Assert
        Assert.Single(overdue.Items);
        Assert.Single(remediated.Items);
        await fixture.Scenario(fixture.OutsiderUserId).When(new ListFindings(fixture.TenantId, fixture.ProgramId,
                "maybe"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
    }

    [Fact]
    public async Task ShouldRejectStaleRevisionGivenConcurrentFindingChanges()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        await fixture.AddActionAsync(finding, fixture.OwnerMemberId, fixture.Today.AddDays(5), "Fix.");

        await fixture.Scenario(fixture.ApproverUserId)
            // Act
            .When(new AddCorrectiveAction(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, finding.FindingId,
                1, "Fix again.", fixture.OwnerMemberId, fixture.Today.AddDays(5)), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Conflict);
    }

    internal static async Task<FindingView> RaiseWithCompletedActionAsync(OperationsFixture fixture,
        Uuid? findingOwner = null)
    {
        var raised = await fixture.RaiseFindingAsync(findingOwner ?? fixture.OwnerMemberId);
        var finding = await fixture.AddActionAsync(raised, fixture.OwnerMemberId, fixture.Today.AddDays(7),
            "Remove stale VPN accounts.");
        return await fixture.CompleteActionAsync(fixture.OwnerUserId, finding, finding.CorrectiveActions[0].ActionId,
            "Removed both accounts.");
    }
}

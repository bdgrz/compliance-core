using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Handlers;
using Badger.Features.Evidence.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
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
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Remediation.Tests;

/// <summary>Every finding command is one immutable authored operation: an exact retry replays, a changed one conflicts.</summary>
public sealed class FindingIdentifiedOperationTests
{
    [Fact]
    public async Task ShouldReplayRegistrationAndConflictGivenRaiseRetryWithChangedIntent()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var raise = fixture.Raise(fixture.OwnerMemberId);
        var first = await fixture.AsAsync(fixture.LeadUserId, raise);
        var version = (await fixture.FindingStreamAsync(raise.FindingId)).Version;

        // Act
        var retry = await fixture.AsAsync(fixture.LeadUserId, raise);
        var changed = await fixture.Scenario(fixture.LeadUserId).When(raise with { Title = "A different finding" }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Equal(first, retry);
        Assert.Equal(1, retry.Revision);
        Assert.Equal(version, (await fixture.FindingStreamAsync(raise.FindingId)).Version);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error!.Kind);
    }

    [Fact]
    public async Task ShouldReplayAcknowledgmentAndConflictGivenAdmissionRetryAfterLaterChange()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var add = new AddCorrectiveAction(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, finding.FindingId, 1,
            "Remove stale access.", fixture.OwnerMemberId, fixture.Today.AddDays(5));
        var first = await fixture.AsAsync(fixture.LeadUserId, add);
        await fixture.AsAsync(fixture.LeadUserId, new ReviseFindingAnalysis(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, finding.FindingId, 2, "Triage.", "low", []));
        var version = (await fixture.FindingStreamAsync(finding.FindingId)).Version;

        // Act
        var retry = await fixture.AsAsync(fixture.LeadUserId, add);
        var changedOwner = await fixture.Scenario(fixture.LeadUserId)
            .When(add with { OwnerMemberId = fixture.BackupMemberId }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var changedRevision = await fixture.Scenario(fixture.LeadUserId)
            .When(add with { ExpectedFindingRevision = 2 }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Equal(first, retry);
        Assert.Equal(add.ActionId, retry.OperationId);
        Assert.Equal(version, (await fixture.FindingStreamAsync(finding.FindingId)).Version);
        Assert.Equal(RequestErrorKind.Conflict, changedOwner.Error!.Kind);
        Assert.Equal(RequestErrorKind.Conflict, changedRevision.Error!.Kind);
    }

    [Fact]
    public async Task ShouldReplayOriginalViewAndConflictGivenCompletionRetryAfterLaterChange()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var raised = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var finding = await fixture.AddActionAsync(raised, fixture.OwnerMemberId, fixture.Today.AddDays(5));
        var actionId = finding.CorrectiveActions[0].ActionId;
        var complete = fixture.Complete(finding, actionId, "Removed.", OperationsFixture.FullSupport);
        var first = await fixture.AsAsync(fixture.OwnerUserId, complete);
        await fixture.AsAsync(fixture.LeadUserId, new ReviseFindingAnalysis(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, finding.FindingId, finding.Revision,
            "Triage.", "low", []));
        var version = (await fixture.ActionAsync(finding.FindingId, actionId)).Version;

        // Act
        var retry = await fixture.AsAsync(fixture.OwnerUserId, complete);
        var changed = await fixture.Scenario(fixture.OwnerUserId).When(complete with { ResolutionNotes = "Other." }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Equal(WireJson.Of(first), WireJson.Of(retry));
        Assert.Equal(2, retry.CorrectiveActions[0].Revision);
        Assert.Equal("high", retry.Severity);
        Assert.Equal(version, (await fixture.ActionAsync(finding.FindingId, actionId)).Version);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error!.Kind);
    }

    [Fact]
    public async Task ShouldReplayOriginalViewAndConflictGivenAcceptanceLinkRetry()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var waiverId = await fixture.ApprovedWaiverAsync(new SeparationOfDutiesWaiverScope(
            SeparationOfDutiesRecordTypes.Finding, finding.FindingId, finding.FindingId, 1,
            SeparationOfDutiesActions.Approve), fixture.LeadMemberId);
        var link = new LinkFindingAcceptance(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, finding.FindingId,
            1, "waiver", waiverId);
        var first = await fixture.AsAsync(fixture.LeadUserId, link);
        var version = (await fixture.FindingStreamAsync(finding.FindingId)).Version;

        // Act
        var retry = await fixture.AsAsync(fixture.LeadUserId, link);
        var changed = await fixture.Scenario(fixture.LeadUserId).When(link with { RecordId = Uuid.CreateVersion4() }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Equal(WireJson.Of(first), WireJson.Of(retry));
        Assert.Equal(version, (await fixture.FindingStreamAsync(finding.FindingId)).Version);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error!.Kind);
    }

    [Fact]
    public async Task ShouldReplayAcknowledgmentAndConflictGivenClosureRetryAfterTheFindingClosed()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await FindingTests.RaiseWithCompletedActionAsync(fixture);
        finding = await fixture.ReportCorrectiveActionOutcomesAsync(finding.FindingId);
        var artifact = await ProposeFindingClosureHandlerTests.ArtifactAsync(fixture, EvidenceInspectionOutcome.Clean);
        var proposed = await fixture.AsAsync(fixture.LeadUserId,
            ProposeFindingClosureHandlerTests.Command(fixture, finding, artifact));
        var review = FindingClosureReviewHandlerTests.Review(fixture, proposed, true);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<ReviewFindingClosureHandler>(scope.ServiceProvider);
        var first = await handler.HandleAsync(
            ProposeFindingClosureHandlerTests.Context(review, fixture.ApproverUserId),
            CancellationToken.None
        );
        Assert.True(first.IsSuccess, first.Error?.Message);
        await fixture.RunClosureAsync(finding.FindingId, review.CommandId);
        var version = (await fixture.FindingStreamAsync(finding.FindingId)).Version;

        // Act
        var retry = await handler.HandleAsync(
            ProposeFindingClosureHandlerTests.Context(review, fixture.ApproverUserId),
            CancellationToken.None
        );
        var changed = await handler.HandleAsync(
            ProposeFindingClosureHandlerTests.Context(
                review with { Comments = "A different rationale." },
                fixture.ApproverUserId
            ),
            CancellationToken.None
        );
        var actor = await handler.HandleAsync(
            ProposeFindingClosureHandlerTests.Context(review, fixture.BackupUserId),
            CancellationToken.None
        );

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(first.Value, retry.Value);
        Assert.Equal(review.CommandId, retry.Value.OperationId);
        Assert.Equal(version, (await fixture.FindingStreamAsync(finding.FindingId)).Version);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, actor.Error?.Kind);
    }

    [Fact]
    public async Task ShouldReplayOriginalViewAndConflictGivenReopeningRetry()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await FindingTests.RaiseWithCompletedActionAsync(fixture);
        var closed = await fixture.CloseAsync(fixture.ApproverUserId, finding);
        var reopen = new ReopenFinding(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, finding.FindingId,
            closed.Revision, "A leaver regained access.");
        var first = await fixture.AsAsync(fixture.LeadUserId, reopen);
        var version = (await fixture.FindingStreamAsync(finding.FindingId)).Version;

        // Act
        var retry = await fixture.AsAsync(fixture.LeadUserId, reopen);
        var changed = await fixture.Scenario(fixture.LeadUserId).When(reopen with { Reason = "Another reason." }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Equal(WireJson.Of(first), WireJson.Of(retry));
        Assert.Equal(version, (await fixture.FindingStreamAsync(finding.FindingId)).Version);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error!.Kind);
    }

    [Fact]
    public async Task ShouldRejectReceiverGivenNonSystemPrincipal()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var stream = new FindingAggregate(fixture.TenantId, fixture.ProgramId, finding.FindingId).Stream;
        var abort = new AbortFindingClosure(Uuid.CreateVersion4(), Uuid.CreateVersion4(), stream, 1, 0,
            new Badger.Features.Proofs.Models.ImmutableContentRef(Uuid.CreateVersion4(), new string("0"[0], 64), 2,
                "application/json", "failure.v1"));

        // Act
        var member = await fixture.Scenario(fixture.LeadUserId).When(abort, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, member.Error!.Kind);
    }
}

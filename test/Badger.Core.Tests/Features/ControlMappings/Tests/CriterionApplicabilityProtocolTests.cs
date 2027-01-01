using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.ControlMappings.Aggregates;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.ControlMappings.Models;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.ControlMappings.Tests;

/// <summary>
///     The per-criterion applicability protocol over the real handlers: proposals, independent reviews and withdrawals
///     are identified operations on one criterion's line; different criteria never conflict and an old decision can
///     no longer be reviewed or withdrawn once another decision is on the line.
/// </summary>
public sealed class CriterionApplicabilityProtocolTests
{
    static readonly Uuid Edition = Uuid.CreateVersion5(Uuid.Empty, "mapping-test-current");

    static ProposeCriterionNotApplicable Propose(ControlCriterionMappingHandlerTests.Fixture fixture,
        string criterion = "CC6.2", long expected = 0, string rationale = "No user accounts are approved.") => new(
        Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, Edition, criterion, expected, rationale);

    static async Task<CriterionApplicabilityRegistration> ProposeAsync(
        ControlCriterionMappingHandlerTests.Fixture fixture, ProposeCriterionNotApplicable request) =>
        (await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId, request)).Value;

    static async Task<long> FactsAsync(ControlCriterionMappingHandlerTests.Fixture fixture, Uuid decisionId)
    {
        await using var scope = fixture.Provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<ApplicabilityReader>();
        var criterion = await reader.LocateAsync(fixture.TenantId, fixture.ProgramId, decisionId);
        return (await reader.ReadLineAsync(fixture.TenantId, fixture.ProgramId, criterion!.EditionId,
            criterion.CriterionIdentifier)).Revision;
    }

    [Fact]
    public async Task ShouldReturnOriginalRegistrationAndConflictOnChangedRationaleGivenSameDecisionId()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var request = Propose(fixture);
        var first = await ProposeAsync(fixture, request);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.ReviewApplicability(first.DecisionId, 1, "accept"));

        // Act
        var retried = await ProposeAsync(fixture, request);

        // Assert
        Assert.Equal(first, retried);
        Assert.Equal(new CriterionApplicabilityRegistration(request.DecisionId, 1, 1), first);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            request with { Rationale = "A different rationale." }, RequestErrorKind.Conflict);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            request with { ExpectedRevision = 1 }, RequestErrorKind.Conflict);
        Assert.Equal(2, await FactsAsync(fixture, request.DecisionId));
    }

    [Fact]
    public async Task ShouldRejectSecondActiveProposalGivenPendingOrAcceptedDecision()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var first = await ProposeAsync(fixture, Propose(fixture));

        // Act
        // Assert
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            Propose(fixture, expected: 1, rationale: "Competing."), RequestErrorKind.Conflict);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.ReviewApplicability(first.DecisionId, 1, "accept"));
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            Propose(fixture, expected: 2, rationale: "Again."), RequestErrorKind.Conflict);
        Assert.Equal(2, await FactsAsync(fixture, first.DecisionId));
    }

    [Fact]
    public async Task ShouldKeepCriteriaIndependentGivenTwoDecisionsAtTheSameExpectedRevision()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();

        // Act
        var accounts = await ProposeAsync(fixture, Propose(fixture, "CC6.2"));
        var access = await ProposeAsync(fixture, Propose(fixture, "CC6.1"));
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.ReviewApplicability(accounts.DecisionId, 1, "reject"));

        // Assert
        Assert.Equal(1, accounts.Revision);
        Assert.Equal(1, access.Revision);
        Assert.Equal(2, await FactsAsync(fixture, accounts.DecisionId));
        Assert.Equal(1, await FactsAsync(fixture, access.DecisionId));
    }

    [Fact]
    public async Task ShouldRefuseOldReviewAndWithdrawalGivenAnotherDecisionOnTheLine()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var first = await ProposeAsync(fixture, Propose(fixture));
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.ReviewApplicability(first.DecisionId, 1, "accept"));
        var withdrawal = new WithdrawCriterionNotApplicable(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            first.DecisionId, 2, "The service now approves accounts.");
        await fixture.Scenario(fixture.AuthorUserId).When(withdrawal, TestContext.Current.CancellationToken).ExpectSuccess();
        var second = await ProposeAsync(fixture, Propose(fixture, expected: 3, rationale: "Not applicable again."));

        // Act
        // Assert
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.ReviewApplicability(first.DecisionId, 4, "accept"), RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AuthorUserId).When(new WithdrawCriterionNotApplicable(Uuid.CreateVersion4(),
                fixture.TenantId, fixture.ProgramId, first.DecisionId, 4, "Old withdrawal."), TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AuthorUserId).When(withdrawal, TestContext.Current.CancellationToken).ExpectSuccess();
        await fixture.Scenario(fixture.AuthorUserId).When(withdrawal with { Rationale = "Changed." }, TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        Assert.Equal(4, await FactsAsync(fixture, second.DecisionId));
    }

    [Fact]
    public async Task ShouldRequireExactWaiverGivenProposerReviewingTheirOwnDecision()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var first = await ProposeAsync(fixture, Propose(fixture));
        var author = RbacIds.Member(fixture.TenantId, fixture.AuthorUserId);
        var exact = await WaiverAsync(fixture, first.DecisionId, 1, author);
        var wrong = await WaiverAsync(fixture, first.DecisionId, 5, author);

        // Act
        // Assert
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            fixture.ReviewApplicability(first.DecisionId, 1, "accept"), RequestErrorKind.Forbidden);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            fixture.ReviewApplicability(first.DecisionId, 1, "accept") with { SeparationOfDutiesWaiverId = wrong },
            RequestErrorKind.Forbidden);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            fixture.ReviewApplicability(first.DecisionId, 1, "accept") with { SeparationOfDutiesWaiverId = exact });
        Assert.Equal(2, await FactsAsync(fixture, first.DecisionId));
    }

    static async Task<Uuid> WaiverAsync(ControlCriterionMappingHandlerTests.Fixture fixture, Uuid decisionId,
        long revision, Uuid beneficiary)
    {
        var waiverId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow.AddMinutes(-5);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new SeparationOfDutiesWaiver(fixture.TenantId,
            waiverId), waiver =>
        {
            Assert.Null(waiver.Record(new SeparationOfDutiesWaiverScope(
                SeparationOfDutiesRecordTypes.CriterionApplicability, decisionId, decisionId, revision,
                SeparationOfDutiesActions.Review), beneficiary, Uuid.CreateVersion4(), "Requester",
                "No other qualified reviewer.", now, now.AddDays(30)));
            return waiver.Approve(Uuid.CreateVersion4(), "Approver", now) is null
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The waiver was not approved."));
        });
        return waiverId;
    }
}

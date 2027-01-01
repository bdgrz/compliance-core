using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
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
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.ControlMappings.Tests;

/// <summary>
///     The per-tuple mapping protocol over the real handlers: proposals are identified operations that return their
///     original registration, different tuples never conflict, competing proposals on one tuple admit exactly one,
///     and review or retirement name the exact proposal.
/// </summary>
public sealed class ControlCriterionMappingProtocolTests
{
    static async Task<Result<ControlCriterionMappingRegistration>> DispatchAsync(
        ControlCriterionMappingHandlerTests.Fixture fixture, ProposeControlCriterionMapping request)
    {
        await using var scope = fixture.Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            PersonalMappingDecisionTransportTests.Context(fixture.AuthorUserId, "direct"), CancellationToken.None);
    }

    static async Task<long> FactsAsync(ControlCriterionMappingHandlerTests.Fixture fixture, Uuid mappingId) =>
        (await ReadLineAsync(fixture, mappingId)).Revision;

    static async Task<ControlCriterionMapping> ReadLineAsync(ControlCriterionMappingHandlerTests.Fixture fixture,
        Uuid mappingId)
    {
        await using var scope = fixture.Provider.CreateAsyncScope();
        var mappings = scope.ServiceProvider.GetRequiredService<ControlMappingReader>();
        var tuple = await mappings.LocateAsync(fixture.TenantId, fixture.ProgramId, mappingId);
        return await mappings.ReadLineAsync(fixture.TenantId, fixture.ProgramId, tuple!.ControlId, tuple.EditionId,
            tuple.CriterionIdentifier);
    }

    [Fact]
    public async Task ShouldReturnOriginalRegistrationAndConflictOnChangedIntentGivenProposalIdReuse()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var request = fixture.Propose("CC6.1");
        var first = await fixture.ProposeAsync(request);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.Review(first.MappingId, first.Revision, "accept"));

        // Act
        var retried = await fixture.ProposeAsync(request);

        // Assert
        Assert.Equal(first, retried);
        Assert.Equal(new ControlCriterionMappingRegistration(request.MappingId, 1, 1), first);
        await fixture.Scenario(fixture.AuthorUserId).When(request with { Rationale = "A different rationale." }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AuthorUserId).When(request with { ApplicabilityExplanation = "Different." }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AuthorUserId).When(request with { ExpectedRevision = 1 }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.ReviewerUserId).When(request, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        Assert.Equal(2, await FactsAsync(fixture, request.MappingId));
    }

    [Fact]
    public async Task ShouldKeepTuplesIndependentGivenDifferentCriteriaAtTheSameExpectedRevision()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();

        // Act
        var access = await fixture.ProposeAsync("CC6.1");
        var accounts = await fixture.ProposeAsync("CC6.2");
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.Review(access.MappingId, access.Revision, "accept"));
        var accountsReview = await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider,
            fixture.ReviewerUserId, fixture.Review(accounts.MappingId, accounts.Revision, "reject"));

        // Assert
        Assert.True(accountsReview.IsSuccess);
        Assert.Equal(1, access.Revision);
        Assert.Equal(1, accounts.Revision);
        Assert.Equal("active", (await fixture.GetAsync(access.MappingId)).Status);
        Assert.Equal("rejected", (await fixture.GetAsync(accounts.MappingId)).Status);
        Assert.Equal(2, await FactsAsync(fixture, access.MappingId));
        Assert.Equal(2, await FactsAsync(fixture, accounts.MappingId));
    }

    [Fact]
    public async Task ShouldAdmitExactlyOneProposalGivenTwoCompetingProposalsOnOneTuple()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var left = fixture.Propose("CC6.1", rationale: "Left proposal.");
        var right = fixture.Propose("CC6.1", rationale: "Right proposal.");

        // Act
        var results = await Task.WhenAll(
            DispatchAsync(fixture, left), DispatchAsync(fixture, right));

        // Assert
        Assert.Single(results, static result => result.IsSuccess);
        Assert.Single(results, static result => result.Error?.Kind == RequestErrorKind.Conflict);
        var winner = results[0].IsSuccess ? left : right;
        var loser = results[0].IsSuccess ? right : left;
        Assert.Equal(1, (await ReadLineAsync(fixture, winner.MappingId)).Revision);
        await using var scope = fixture.Provider.CreateAsyncScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<ControlMappingReader>()
            .LocateAsync(fixture.TenantId, fixture.ProgramId, loser.MappingId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRefuseReviewAndRetirementGivenUnknownProposalOrStaleRevision()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var first = await fixture.ProposeAsync("CC6.1");

        // Act
        // Assert
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.Review(Uuid.CreateVersion4(), 1, "accept"), RequestErrorKind.NotFound);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.Review(first.MappingId, 0, "accept"), RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.ReviewerUserId).When(new RetireControlCriterionMapping(Uuid.CreateVersion4(),
                fixture.TenantId, fixture.ProgramId, Uuid.CreateVersion4(), 1, "Gone."), TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.NotFound);
        await fixture.Scenario(fixture.ReviewerUserId).When(new RetireControlCriterionMapping(Uuid.CreateVersion4(),
                fixture.TenantId, fixture.ProgramId, first.MappingId, 1, "Not reviewed yet."), TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        Assert.Equal(1, await FactsAsync(fixture, first.MappingId));
    }

    [Fact]
    public async Task ShouldRefuseOldRetirementAndReviewGivenNewerAcceptedSuccessor()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var first = await fixture.ProposeAsync("CC6.1");
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.Review(first.MappingId, 1, "accept"));
        var second = await fixture.ProposeAsync("CC6.1", 2, "Narrowed rationale");
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.Review(second.MappingId, second.Revision, "accept"));

        // Act
        // Assert
        await fixture.Scenario(fixture.ReviewerUserId).When(new RetireControlCriterionMapping(Uuid.CreateVersion4(),
                fixture.TenantId, fixture.ProgramId, first.MappingId, 4, "Old retirement."), TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            fixture.Review(first.MappingId, 4, "accept"), RequestErrorKind.Conflict);
        var line = await fixture.GetAsync(second.MappingId);
        Assert.Equal("active", line.Status);
        Assert.Equal(second.MappingId, line.Versions[line.ActiveVersionNumber!.Value - 1].MappingId);
        Assert.Equal(4, line.Revision);
    }

    [Fact]
    public async Task ShouldReturnOriginalReviewAndRetirementGivenExactRetriesAfterLaterChanges()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var first = await fixture.ProposeAsync("CC6.1");
        var review = fixture.Review(first.MappingId, 1, "accept");
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, review);
        var retire = new RetireControlCriterionMapping(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            first.MappingId, 2, "The control no longer addresses access provisioning.");
        await fixture.Scenario(fixture.ReviewerUserId).When(retire, TestContext.Current.CancellationToken).ExpectSuccess();
        var second = await fixture.ProposeAsync("CC6.1", 3, "A fresh rationale.");

        // Act
        var reviewAgain = await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            review);
        var retireAgain = await fixture.Scenario(fixture.ReviewerUserId).When(retire, TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        Assert.True(reviewAgain.IsSuccess);
        Assert.True(retireAgain.IsSuccess);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId,
            review with { Rationale = "Changed." }, RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.ReviewerUserId).When(retire with { Rationale = "Changed." }, TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        Assert.Equal(4, (await ReadLineAsync(fixture, first.MappingId)).Revision);
        Assert.Equal(first.MappingId, (await fixture.GetAsync(second.MappingId)).MappingId);
    }

    [Fact]
    public async Task ShouldRequireExactWaiverGivenProposerReviewingTheirOwnMapping()
    {
        // Arrange
        var fixture = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
        var first = await fixture.ProposeAsync("CC6.1");
        var authorMember = RbacIds.Member(fixture.TenantId, fixture.AuthorUserId);
        var wrong = await ApprovedWaiverAsync(fixture, first.MappingId, 7, authorMember);
        var exact = await ApprovedWaiverAsync(fixture, first.MappingId, 1, authorMember);

        // Act
        // Assert
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            fixture.Review(first.MappingId, 1, "accept"), RequestErrorKind.Forbidden);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            fixture.Review(first.MappingId, 1, "accept") with { SeparationOfDutiesWaiverId = wrong },
            RequestErrorKind.Forbidden);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId,
            fixture.Review(first.MappingId, 1, "accept") with { SeparationOfDutiesWaiverId = exact });
        Assert.Equal(exact, (await fixture.GetAsync(first.MappingId)).Versions[0].SeparationOfDutiesWaiverId);
    }

    static async Task<Uuid> ApprovedWaiverAsync(ControlCriterionMappingHandlerTests.Fixture fixture, Uuid mappingId,
        long revision, Uuid beneficiary)
    {
        var waiverId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow.AddMinutes(-5);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new SeparationOfDutiesWaiver(fixture.TenantId,
            waiverId), waiver =>
        {
            Assert.Null(waiver.Record(new SeparationOfDutiesWaiverScope(
                SeparationOfDutiesRecordTypes.ControlCriterionMapping, mappingId, mappingId, revision,
                SeparationOfDutiesActions.Review), beneficiary, Uuid.CreateVersion4(), "Requester",
                "No other qualified reviewer.", now, now.AddDays(30)));
            return waiver.Approve(Uuid.CreateVersion4(), "Approver", now) is null
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The waiver was not approved."));
        });
        return waiverId;
    }
}

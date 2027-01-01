using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.ControlMappings.Aggregates;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.ControlMappings.Handlers;
using Badger.Features.ControlMappings.History;
using Badger.Features.ControlMappings.Models;
using Badger.Features.ControlMappings.Queries;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Criteria.Contracts;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Readers;
using Badger.Features.Criteria.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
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
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
namespace Badger.Tests.Features.ControlMappings.Tests;

public sealed class ControlCriterionMappingHandlerTests
{
    static readonly Uuid CurrentEdition = Uuid.CreateVersion5(Uuid.Empty, "mapping-test-current");
    static readonly Uuid NextEdition = Uuid.CreateVersion5(Uuid.Empty, "mapping-test-next");
    const string FocusIdentifier = "bdgrz:focus:cc6.1-access";

    [Fact]
    public async Task ShouldRefuseWithoutFactGivenCriterionOutcomeIsPending()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync(services =>
            services.AddSingleton<ICriteriaEntryAuthority>(new TestCriteriaEntryAuthority(TestCatalog(),
                CriteriaEntryAuthorityStatus.Pending)));
        var request = fixture.Propose("CC6.1");
        var owner = new ControlCriterionMapping(request.TenantId, request.ProgramId, request.ControlId,
            request.EditionId, request.CriterionIdentifier, request.MappingId);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();

        // Act
        await fixture.Scenario(fixture.AuthorUserId).When(request, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var recorded = new List<DomainEventRecord>();
        await foreach (var record in events.ReadAsync(owner.Stream, 0, CancellationToken.None))
            recorded.Add(record);

        // Assert
        Assert.Empty(recorded);
    }

    [Fact]
    public async Task ShouldCountOnlyAcceptedMappingsGivenPendingProposalThenIndependentReview()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var registration = await fixture.ProposeAsync("CC6.1");
        var pending = await fixture.CoverageAsync("CC6.1");

        // Act
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.Review(registration.MappingId, registration.Revision, "accept"));

        // Assert
        Assert.Equal("unmapped", pending.CoverageState);
        Assert.Empty(pending.MappedControls);
        Assert.Equal(1, pending.PendingProposalCount);
        var mapped = await fixture.CoverageAsync("CC6.1");
        Assert.Equal("mapped", mapped.CoverageState);
        var reference = Assert.Single(mapped.MappedControls);
        Assert.Equal(fixture.ControlId, reference.ControlId);
        Assert.Equal(fixture.ControlVersionId, reference.ControlVersionId);
        Assert.Equal(0, mapped.PendingProposalCount);
        var unmapped = await fixture.QueryAsync<ListCriteriaCoverage, Page<CriterionCoverageView>>(
            new ListCriteriaCoverage(fixture.TenantId, fixture.ProgramId,
                CoverageState: "unmapped"));
        Assert.Equal(["CC6.2", FocusIdentifier], unmapped.Items.Select(item => item.Identifier));
    }

    [Fact]
    public async Task ShouldRejectReviewGivenProposerReviewsOwnMapping()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var registration = await fixture.ProposeAsync("CC6.1");

        // Act
        // Assert
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId, fixture.Review(registration.MappingId, registration.Revision, "accept"), RequestErrorKind.Forbidden);
        var mapping = await fixture.GetAsync(registration.MappingId);
        Assert.Equal("pending", mapping.Status);
        Assert.Equal("unmapped", (await fixture.CoverageAsync("CC6.1")).CoverageState);
    }

    [Fact]
    public async Task ShouldRejectProposalGivenEditionNotSelectedByProgram()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();

        await fixture.Scenario(fixture.AuthorUserId)
            // Act
            .When(fixture.Propose("CC6.1", NextEdition), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AuthorUserId)
            .When(fixture.Propose("CC9.9"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
    }

    [Fact]
    public async Task ShouldRejectProposalGivenControlVersionIsNotApproved()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();

        await fixture.Scenario(fixture.AuthorUserId)
            // Act
            .When(fixture.Propose("CC6.1") with { ControlVersionId = Uuid.CreateVersion4() }, TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AuthorUserId)
            .When(fixture.Propose("CC6.1") with { ControlId = Uuid.CreateVersion4() }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
    }

    [Fact]
    public async Task ShouldRejectDuplicateGivenAcceptedMappingWithSameContent()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var proposal = fixture.Propose("CC6.1");
        var first = await fixture.ProposeAsync(proposal);
        var retry = await fixture.ProposeAsync(proposal);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.Review(first.MappingId, first.Revision, "accept"));
        var retryAfterReview = await fixture.ProposeAsync(proposal);

        await fixture.Scenario(fixture.AuthorUserId)
            // Act
            .When(fixture.Propose("CC6.1") with { ExpectedRevision = 2 }, TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Conflict);
        Assert.Equal(first, retry);
        Assert.Equal(first, retryAfterReview);
        await fixture.Scenario(fixture.AuthorUserId)
            .When(fixture.Propose("CC6.1") with { Rationale = "Changed", ExpectedRevision = 1 }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var coverage = await fixture.CoverageAsync("CC6.1");
        Assert.Single(coverage.MappedControls);
    }

    [Fact]
    public async Task ShouldPreserveVersionHistoryGivenRemappingAndRetirement()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var first = await fixture.ProposeAsync("CC6.1");
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.Review(first.MappingId, 1, "accept"));
        var second = await fixture.ProposeAsync("CC6.1", 2, "Narrowed rationale");
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.Review(second.MappingId, second.Revision, "accept"));

        await fixture.Scenario(fixture.ReviewerUserId)
            // Act
            .When(new RetireControlCriterionMapping(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                second.MappingId, 4, "The control no longer addresses access provisioning."), TestContext.Current.CancellationToken)
            // Assert
            .ExpectSuccess();
        var mapping = await fixture.GetAsync(first.MappingId);
        Assert.Equal("retired", mapping.Status);
        Assert.Equal(5, mapping.Revision);
        Assert.Equal(["superseded", "retired"], mapping.Versions.Select(v => v.Status));
        Assert.Equal("Narrowed rationale", mapping.Versions[1].Rationale);
        Assert.NotNull(mapping.Versions[0].ReviewedBy);
        Assert.Equal("unmapped", (await fixture.CoverageAsync("CC6.1")).CoverageState);
    }

    [Fact]
    public async Task ShouldNotUseStaticCatalogGivenEditionWasNeverSelected()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();

        // Act
        await fixture.Scenario(fixture.ReviewerUserId)
            .When(new ListCriteriaCoverage(fixture.TenantId, fixture.ProgramId, NextEdition), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldKeepHistoricalEditionCoverageGivenProgramSelectsLaterEdition()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var first = await fixture.ProposeAsync(FocusIdentifier);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.Review(first.MappingId, 1, "accept"));

        // Act
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new ProgramRules(fixture.TenantId, fixture.ProgramId), program =>
                Command(program.SelectCriteriaEdition(2, NextEdition, Uuid.CreateVersion4(),
                    "Admin", DateTimeOffset.UtcNow)));

        // Assert
        var historical = await fixture.QueryAsync<ListCriteriaCoverage,
            Page<CriterionCoverageView>>(new ListCriteriaCoverage(fixture.TenantId,
            fixture.ProgramId, CurrentEdition, Kind: "point_of_focus"));
        Assert.Equal("mapped", Assert.Single(historical.Items).CoverageState);
        var current = await fixture.QueryAsync<ListCriteriaCoverage, Page<CriterionCoverageView>>(
            new ListCriteriaCoverage(fixture.TenantId, fixture.ProgramId));
        Assert.All(current.Items, item => Assert.Equal("unmapped", item.CoverageState));
        Assert.All(current.Items, item => Assert.Equal(NextEdition, item.EditionId));
        var mappings = await fixture.QueryAsync<ListControlCriterionMappings,
            Page<ControlCriterionMappingView>>(new ListControlCriterionMappings(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId));
        Assert.Equal(CurrentEdition, Assert.Single(mappings.Items).EditionId);
    }

    [Fact]
    public async Task ShouldReturnNotFoundGivenMappingFromAnotherProgram()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var registration = await fixture.ProposeAsync("CC6.1");

        await fixture.Scenario(fixture.ReviewerUserId)
            // Act
            .When(new GetControlCriterionMapping(fixture.TenantId, Uuid.CreateVersion4(),
                registration.MappingId), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.NotFound);
        await fixture.Scenario(fixture.ReviewerUserId)
            .When(new GetControlCriterionMapping(Uuid.CreateVersion4(), fixture.ProgramId,
                registration.MappingId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
    }

    [Fact]
    public async Task ShouldReportNotApplicableGivenIndependentlyAcceptedDecision()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var proposed = await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId, new ProposeCriterionNotApplicable(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                CurrentEdition, "CC6.2", 0, "No user accounts are approved by the service."));
        var registration = proposed.Value;
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId, fixture.ReviewApplicability(registration.DecisionId, 1, "accept"), RequestErrorKind.Forbidden);
        var pending = await fixture.CoverageAsync("CC6.2");

        // Act
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.ReviewApplicability(registration.DecisionId, 1, "accept"));

        // Assert
        Assert.Equal("unmapped", pending.CoverageState);
        var excluded = await fixture.CoverageAsync("CC6.2");
        Assert.Equal("not_applicable", excluded.CoverageState);
        Assert.Equal(registration.DecisionId, excluded.NotApplicableDecisionId);
        var filtered = await fixture.QueryAsync<ListCriteriaCoverage,
            Page<CriterionCoverageView>>(new ListCriteriaCoverage(fixture.TenantId,
            fixture.ProgramId, CoverageState: "not_applicable"));
        Assert.Equal(["CC6.2"], filtered.Items.Select(item => item.Identifier));
        var decisions = await fixture.QueryAsync<ListCriterionApplicability,
            Page<CriterionApplicabilityView>>(new ListCriterionApplicability(fixture.TenantId,
            fixture.ProgramId, Status: "not_applicable"));
        var decision = Assert.Single(decisions.Items);
        Assert.Equal("accepted", decision.Versions[0].Status);
        await fixture.Scenario(fixture.AuthorUserId)
            .When(new WithdrawCriterionNotApplicable(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                registration.DecisionId, 2, "The service now approves accounts."), TestContext.Current.CancellationToken)
            .ExpectSuccess();
        Assert.Equal("unmapped", (await fixture.CoverageAsync("CC6.2")).CoverageState);
        var withdrawn = await fixture.QueryAsync<GetCriterionApplicability,
            CriterionApplicabilityView>(new GetCriterionApplicability(fixture.TenantId,
            fixture.ProgramId, registration.DecisionId));
        Assert.Equal("withdrawn", withdrawn.Status);
    }

    [Fact]
    public async Task ShouldRejectNotApplicableGivenPointOfFocusOrUnselectedEdition()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();

        // Act
        // Assert
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId, new ProposeCriterionNotApplicable(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                CurrentEdition, FocusIdentifier, 0, "Not applicable."), RequestErrorKind.Validation);
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.AuthorUserId, new ProposeCriterionNotApplicable(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                NextEdition, "CC6.2", 0, "Not applicable."), RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldFlagRemapRequiredGivenApprovedSuccessorControlVersion()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var registration = await fixture.ProposeAsync("CC6.1");
        await PersonalMappingDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ReviewerUserId, fixture.Review(registration.MappingId, registration.Revision, "accept"));
        var before = Assert.Single((await fixture.CoverageAsync("CC6.1")).MappedControls);

        // Act
        await fixture.ApproveSuccessorAsync();

        // Assert
        Assert.False(before.RemapRequired);
        var after = Assert.Single((await fixture.CoverageAsync("CC6.1")).MappedControls);
        Assert.True(after.RemapRequired);
        Assert.Equal(fixture.ControlVersionId, after.ControlVersionId);
    }

    [Fact]
    public async Task ShouldReturnTransientConflictGivenCoverageProjectionBehindSource()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        await fixture.ProposeAsync("CC6.1");

        await fixture.Scenario(fixture.ReviewerUserId)
            // Act
            .When(new ListCriteriaCoverage(fixture.TenantId, fixture.ProgramId), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.ReviewerUserId)
            .When(new ListControlCriterionMappings(fixture.TenantId, fixture.ProgramId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        Assert.Single((await fixture.QueryAsync<ListControlCriterionMappings,
            Page<ControlCriterionMappingView>>(new ListControlCriterionMappings(
            fixture.TenantId, fixture.ProgramId))).Items);
    }

    static Result Command(CommandFailure? failure) => failure is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, failure.Message!));

    internal static CriteriaCatalog TestCatalog() => ControlMappingTestData.TestCatalog();

    internal sealed class Fixture
    {
        public required ServiceProvider Provider { get; init; }
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ProgramId { get; } = Uuid.CreateVersion4();
        public Uuid AuthorUserId { get; } = Uuid.CreateVersion4();
        public Uuid ReviewerUserId { get; } = Uuid.CreateVersion4();
        public Uuid ControlId => ControlDraft.IdFor(TenantId, ProgramId, "AC-MAP");
        public Uuid ControlVersionId => ControlVersionIds.Initial(ControlId);

        public static async Task<Fixture> CreateAsync(Action<IServiceCollection>? configure = null)
        {
            var provider = ProgramManagementServices.Build(
                new RecordingPermissionAuthorizer(allowed: true),
                portia => portia.AddRequestHandler<ProposeControlCriterionMappingHandler>()
                    .AddRequestHandler<ReviewControlCriterionMappingHandler>()
                    .AddRequestHandler<RetireControlCriterionMappingHandler>()
                    .AddRequestHandler<GetControlCriterionMappingHandler>()
                    .AddRequestHandler<ListControlCriterionMappingsHandler>()
                    .AddRequestHandler<ListCriteriaCoverageHandler>()
                    .AddRequestHandler<ProposeCriterionNotApplicableHandler>()
                    .AddRequestHandler<ReviewCriterionApplicabilityHandler>()
                    .AddRequestHandler<WithdrawCriterionNotApplicableHandler>()
                    .AddRequestHandler<GetCriterionApplicabilityHandler>()
                    .AddRequestHandler<ListCriterionApplicabilityHandler>(),
                services =>
                {
                    var catalog = TestCatalog();
                    services.AddSingleton<ICriteriaCatalog>(catalog)
                    .AddSingleton<ICriteriaEntryAuthority>(new TestCriteriaEntryAuthority(catalog))
                    .AddScoped<ICriteriaTextOverlayReader, EmptyCriteriaTextOverlayReader>()
                    .AddScoped<ControlActivationSource>()
                    .AddCoverageProjections();
                    configure?.Invoke(services);
                });
            var fixture = new Fixture { Provider = provider };
            var now = DateTimeOffset.UtcNow;
            var admin = Uuid.CreateVersion4();
            await ProgramManagementServices.SeedAsync(provider,
                new ProgramRules(fixture.TenantId, fixture.ProgramId), program =>
                    Command(program.Create("SOC 2", new ProgramPlan(null, null, null, null, null,
                        null), admin, "Admin", now)));
            await ProgramManagementServices.SeedAsync(provider,
                new ProgramRules(fixture.TenantId, fixture.ProgramId), program =>
                    Command(program.SelectCriteriaEdition(1, CurrentEdition, admin, "Admin", now)));
            var owner = Uuid.CreateVersion4();
            var reviewId = Uuid.CreateVersion4();
            await ProgramManagementServices.SeedAsync(provider,
                new ControlRules(fixture.TenantId, fixture.ControlId), control =>
                {
                    var created = control.Create(fixture.ProgramId, Uuid.CreateVersion4(),
                        "AC-MAP", new ControlDraftContent("Access review", "Review access",
                            "Management reviews access", "Quarterly review.", ["Record"]),
                        admin, "Admin", now);
                    Assert.True(created.IsSuccess);
                    Assert.Null(control.AssignResponsibility(new ResponsibilityScope("control",
                            fixture.ControlId, fixture.ControlVersionId, 1), Uuid.CreateVersion4(),
                        owner, ResponsibilityType.ControlOwner, admin, "Admin", now,
                        now.AddMinutes(-1), null, []));
                    Assert.Null(control.Review(fixture.ProgramId, 1, reviewId, "accept", "Ok",
                        Uuid.CreateVersion4(), "Reviewer", now));
                    return Command(control.Approve(fixture.ProgramId, 1, Uuid.CreateVersion4(),
                        reviewId, new DateOnly(2026, 10, 1), "Ready", new HashSet<Uuid> { owner },
                        Uuid.CreateVersion4(), "Approver", now));
                });
            return fixture;
        }

        public RequestScenario Scenario(Uuid userId) => RequestScenario.For(Provider)
            .GivenActor(ProgramManagementServices.Actor(userId));

        public ProposeControlCriterionMapping Propose(string identifier, Uuid? edition = null,
            long expectedRevision = 0, string rationale = "Access reviews restrict access.") =>
            new(Uuid.CreateVersion4(), TenantId, ProgramId, ControlId, ControlVersionId, edition ?? CurrentEdition,
                identifier, expectedRevision, rationale,
                "Applies to every production system in scope.");

        public async Task<ControlCriterionMappingRegistration> ProposeAsync(string identifier,
            long expectedRevision = 0, string rationale = "Access reviews restrict access.") =>
            await ProposeAsync(Propose(identifier, null, expectedRevision, rationale));

        public async Task<ControlCriterionMappingRegistration> ProposeAsync(ProposeControlCriterionMapping request)
        {
            var result = await Scenario(AuthorUserId).When(request).ExpectSuccess();
            return result.Value;
        }

        public ReviewCriterionApplicability ReviewApplicability(Uuid decisionId, long revision,
            string outcome) => new(Uuid.CreateVersion4(), TenantId, ProgramId, decisionId, revision, outcome,
            "The rationale is supported.");

        public Task ApproveSuccessorAsync()
        {
            var now = DateTimeOffset.UtcNow;
            var author = Uuid.CreateVersion4();
            var owner = Uuid.CreateVersion4();
            var reviewId = Uuid.CreateVersion4();
            return ProgramManagementServices.SeedAsync(Provider,
                new ControlRules(TenantId, ControlId), control =>
                {
                    Assert.Null(control.ProposeSuccessor(ProgramId, ControlVersionId,
                        new ControlDraftContent("Access review v2", "Review access",
                            "Management reviews access", "Monthly review.", ["Record"]),
                        author, "Author", now));
                    Assert.Null(control.AssignResponsibility(new ResponsibilityScope("control",
                            ControlId, control.DraftVersionId, control.Revision),
                        Uuid.CreateVersion4(), owner, ResponsibilityType.ControlOwner, author,
                        "Author", now, now.AddMinutes(-1), null, []));
                    Assert.Null(control.Review(ProgramId, control.Revision, reviewId, "accept",
                        "Ok", Uuid.CreateVersion4(), "Reviewer", now));
                    return Command(control.Approve(ProgramId, control.Revision,
                        Uuid.CreateVersion4(), reviewId, new DateOnly(2026, 11, 1), "Ready",
                        new HashSet<Uuid> { owner }, Uuid.CreateVersion4(), "Approver", now,
                        impactDigest: "DIGEST"));
                });
        }

        public ReviewControlCriterionMapping Review(Uuid mappingId, long revision,
            string outcome) => new(Uuid.CreateVersion4(), TenantId, ProgramId, mappingId, revision, outcome,
            "The rationale matches the criterion.");

        public Task<ControlCriterionMappingView> GetAsync(Uuid mappingId) =>
            QueryAsync<GetControlCriterionMapping, ControlCriterionMappingView>(
                new GetControlCriterionMapping(TenantId, ProgramId, mappingId));

        public async Task<CriterionCoverageView> CoverageAsync(string identifier)
        {
            var page = await QueryAsync<ListCriteriaCoverage, Page<CriterionCoverageView>>(
                new ListCriteriaCoverage(TenantId, ProgramId));
            return Assert.Single(page.Items, item => item.Identifier == identifier);
        }

        public async Task<TOut> QueryAsync<TRequest, TOut>(TRequest request)
            where TRequest : IRequest<TOut>
        {
            await CoverageProjections.CatchUpAsync(Provider, TenantId);
            var result = await Scenario(ReviewerUserId).When(request).ExpectSuccess();
            return result.Value;
        }
    }
}

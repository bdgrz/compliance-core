using Badger.Tests.Testing;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Handlers;
using Badger.Features.Controls.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.Controls.Tests;

public sealed class ControlActivationHandlerTests
{
    static readonly DateOnly EffectiveFrom = new(2026, 10, 1);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReplayOnePersonalControlDecisionGivenSameCommandAndChangedIntent(bool approval)
    {
        // Arrange
        var fixture = await Fixture.CreateAsync(activationEnabled: true);
        var commandId = Uuid.CreateVersion4();
        var reviewId = approval ? await fixture.ReviewAsync() : Uuid.Empty;
        IRequest request = approval
            ? new ApproveControl(commandId, fixture.TenantId, fixture.ProgramId, fixture.ControlId,
                1, reviewId, EffectiveFrom, "Approved")
            : new ReviewControl(commandId, fixture.TenantId, fixture.ProgramId, fixture.ControlId,
                1, "accept", "Reviewed");
        var user = approval ? fixture.ApproverUserId : fixture.ReviewerUserId;
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, user, request);
        var before = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlRules(fixture.TenantId, fixture.ControlId));
        IRequest changed = request switch
        {
            ApproveControl command => command with { Rationale = "Changed" },
            ReviewControl command => command with { Rationale = "Changed" },
            _ => throw new InvalidOperationException(),
        };

        // Act
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, user, request);
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, user, changed, RequestErrorKind.Conflict);
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, user,
            new ReviewControl(fixture.ControlId, fixture.TenantId, fixture.ProgramId, fixture.ControlId,
                1, "accept", "Creation identity reused"), RequestErrorKind.Conflict);
        var after = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlRules(fixture.TenantId, fixture.ControlId));

        // Assert
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
        Assert.Equal(before.ReadDecisions(), after.ReadDecisions());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReplayAcceptedDecisionGivenEmissionGateLaterDisabled(bool approval)
    {
        // Arrange
        var fixture = await Fixture.CreateAsync(activationEnabled: true);
        var commandId = Uuid.CreateVersion4();
        var reviewId = approval ? await fixture.ReviewAsync() : Uuid.Empty;
        var user = approval ? fixture.ApproverUserId : fixture.ReviewerUserId;
        IRequest request = approval
            ? new ApproveControl(commandId, fixture.TenantId, fixture.ProgramId, fixture.ControlId,
                1, reviewId, EffectiveFrom, "Approved")
            : new ReviewControl(commandId, fixture.TenantId, fixture.ProgramId, fixture.ControlId,
                1, "accept", "Reviewed");
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, user, request);
        var before = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlRules(fixture.TenantId, fixture.ControlId));
        await using var scope = fixture.Provider.CreateAsyncScope();
        var dispatch = new RequestDispatchContext(ProgramManagementServices.Actor(user),
            new HttpInvocation("PUT", "/synthetic/control-decision", null, "gate-replay"));
        var disabled = new ControlActivationReleaseGate(false);

        // Act
        var replay = request switch
        {
            ApproveControl command => await ActivatorUtilities.CreateInstance<ApproveControlHandler>(
                scope.ServiceProvider, disabled).HandleAsync(new Cntryl.Portia.RequestContext<ApproveControl>(
                command, dispatch), CancellationToken.None),
            ReviewControl command => await ActivatorUtilities.CreateInstance<ReviewControlHandler>(
                scope.ServiceProvider, disabled).HandleAsync(new Cntryl.Portia.RequestContext<ReviewControl>(
                command, dispatch), CancellationToken.None),
            _ => throw new InvalidOperationException(),
        };
        var after = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlRules(fixture.TenantId, fixture.ControlId));

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
    }

    [Fact]
    public async Task ShouldRejectActivationGivenSuspendedOwnerThenActivateGivenReinstatedOwner()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync(activationEnabled: true);
        await fixture.SuspendOwnerAsync();
        var reviewId = await fixture.ReviewAsync();

        // Act
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId, fixture.Approve(reviewId), RequestErrorKind.Conflict);
        await fixture.ReinstateOwnerAsync();
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId, fixture.Approve(reviewId));
        // Assert
        var version = await fixture.QueryAsync<GetEffectiveControlVersion, ControlVersionView>(
            new GetEffectiveControlVersion(fixture.TenantId, fixture.ProgramId, fixture.ControlId,
                EffectiveFrom));
        Assert.Equal(fixture.OwnerMemberId, version.OwnerMemberId);
        var before = await fixture.QueryFailureAsync(new GetEffectiveControlVersion(
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, EffectiveFrom.AddDays(-1)));
        Assert.Equal(RequestErrorKind.NotFound, before);
        var decisions = await fixture.QueryAsync<ListControlDecisions, Page<ControlDecisionView>>(
            new ListControlDecisions(fixture.TenantId, fixture.ProgramId, fixture.ControlId, 1));
        Assert.Equal("review", Assert.Single(decisions.Items).Kind);
        Assert.NotNull(decisions.NextCursor);
        var next = await fixture.QueryAsync<ListControlDecisions, Page<ControlDecisionView>>(
            new ListControlDecisions(fixture.TenantId, fixture.ProgramId, fixture.ControlId, 1,
                decisions.NextCursor));
        Assert.Equal("approval", Assert.Single(next.Items).Kind);
        Assert.Null(next.NextCursor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseOwnDecisionGivenAnyMemberLinkedToDesignatedOwnerAfterDesignation(bool approval)
    {
        // Arrange
        var fixture = await Fixture.CreateAsync(activationEnabled: true);
        var person = await fixture.DesignatePersonAsync();
        var reviewId = approval ? await fixture.ReviewAsync() : Uuid.Empty;
        var user = approval ? fixture.ApproverUserId : fixture.ReviewerUserId;
        await PersonLinkProcess.LinkAsync(fixture.Provider, fixture.TenantId, person, Uuid.CreateVersion4(),
            TestContext.Current.CancellationToken);
        await PersonLinkProcess.LinkAsync(fixture.Provider, fixture.TenantId, person, user,
            TestContext.Current.CancellationToken);
        var before = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlRules(fixture.TenantId, fixture.ControlId));
        IRequest request = approval
            ? fixture.Approve(reviewId)
            : new ReviewControl(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.ControlId,
                1, "accept", "My own control.");

        // Act
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, user, request, RequestErrorKind.Forbidden);
        var after = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlRules(fixture.TenantId, fixture.ControlId));

        // Assert
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
        Assert.False(after.IsApproved);
    }

    [Fact]
    public async Task ShouldRejectReviewGivenDisabledReleaseGate()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync(activationEnabled: false);

        // Act
        await PersonalControlDecisionTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId, new ReviewControl(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.ControlId, 1,
                "accept", "Reviewed"), RequestErrorKind.Conflict);
        // Assert
        var source = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlRules(fixture.TenantId, fixture.ControlId));
        Assert.Empty(source.ReadDecisions());
    }

    [Fact]
    public async Task ShouldReturnNotFoundGivenControlFromAnotherProgram()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync(activationEnabled: true);

        // Act
        var error = await fixture.QueryFailureAsync(new GetCurrentControlVersion(
            fixture.TenantId, Uuid.CreateVersion4(), fixture.ControlId));

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, error);
    }

    sealed class Fixture
    {
        public required ServiceProvider Provider { get; init; }
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ProgramId { get; } = Uuid.CreateVersion4();
        public Uuid AuthorUserId { get; } = Uuid.CreateVersion4();
        public Uuid ReviewerUserId { get; } = Uuid.CreateVersion4();
        public Uuid ApproverUserId { get; } = Uuid.CreateVersion4();
        public Uuid OwnerUserId { get; } = Uuid.CreateVersion4();
        public Uuid ControlId => ControlDraft.IdFor(TenantId, ProgramId, "AC-HTTP");
        public Uuid OwnerMemberId => RbacIds.Member(TenantId, OwnerUserId);

        public static async Task<Fixture> CreateAsync(bool activationEnabled)
        {
            var provider = ProgramManagementServices.Build(
                new RecordingPermissionAuthorizer(allowed: true),
                portia => portia.AddRequestHandler<ReviewControlHandler>()
                    .AddRequestHandler<ApproveControlHandler>()
                    .AddRequestHandler<GetCurrentControlVersionHandler>()
                    .AddRequestHandler<GetEffectiveControlVersionHandler>()
                    .AddRequestHandler<ListControlDecisionsHandler>(),
                services => services
                    .AddSingleton(new ControlActivationReleaseGate(activationEnabled))
                    .AddScoped<ControlActivationSource>()
                    .AddSingleton(new ControlLifecycleReleaseGate(false))
                    .AddScoped<ControlImpactService>()
                    .AddSingleton<IControlApplicabilityReferenceValidator, AcceptingValidator>());
            var fixture = new Fixture { Provider = provider };
            var now = DateTimeOffset.UtcNow;
            await ProgramManagementServices.SeedAsync(provider,
                new ControlRules(fixture.TenantId, fixture.ControlId), control => control.Create(
                    fixture.ProgramId, Uuid.CreateVersion4(), "AC-HTTP", new ControlDraftContent(
                        "Access review", "Review access", "Management reviews access",
                        "The security lead reviews access quarterly.", ["Dated review record"]),
                    RbacIds.Member(fixture.TenantId, fixture.AuthorUserId), "Author", now));
            await ProgramManagementServices.SeedAsync(provider,
                new Member(fixture.TenantId, fixture.OwnerUserId), member => member.Register());
            await ProgramManagementServices.SeedAsync(provider,
                new ControlRules(fixture.TenantId, fixture.ControlId), control =>
                    CommandResult(control.AssignResponsibility(new ResponsibilityScope("control",
                            fixture.ControlId, ControlVersionIds.Initial(fixture.ControlId), 1),
                        Uuid.CreateVersion4(), fixture.OwnerMemberId,
                        ResponsibilityType.ControlOwner,
                        RbacIds.Member(fixture.TenantId, fixture.AuthorUserId), "Author", now,
                        now.AddMinutes(-1), null, [])));
            return fixture;
        }

        public RequestScenario Scenario(Uuid userId) => RequestScenario.For(Provider)
            .GivenActor(ProgramManagementServices.Actor(userId));

        public ApproveControl Approve(Uuid reviewId) => new(Uuid.CreateVersion4(), TenantId, ProgramId, ControlId, 1,
            reviewId, EffectiveFrom, "Ready to operate.");

        /// <summary>Designates a recorded person who has no member link yet.</summary>
        public async Task<Uuid> DesignatePersonAsync()
        {
            var person = Uuid.CreateVersion4();
            var author = RbacIds.Member(TenantId, AuthorUserId);
            var actor = ActorReference.ForMember(author, "Author");
            await ProgramManagementServices.SeedAsync(Provider, new PersonRules(TenantId, person),
                rules => rules.Record("Control owner", null, actor, DateTimeOffset.UtcNow));
            await ProgramManagementServices.SeedAsync(Provider, new ControlRules(TenantId, ControlId), control =>
                CommandResult(control.DesignatePersonOwner(ProgramId, 1, Uuid.CreateVersion4(), person, [],
                    "Accountable owner.", author, actor, DateTimeOffset.UtcNow)));
            return person;
        }

        public async Task<Uuid> ReviewAsync()
        {
            var requestId = Uuid.CreateVersion4();
            await PersonalControlDecisionTransportTests.HttpAsync(Provider, ReviewerUserId,
                new ReviewControl(requestId, TenantId, ProgramId, ControlId, 1, "accept", "Reviewed"),
                metadata: new RequestMetadata(requestId, requestId, null));
            return requestId;
        }

        public Task SuspendOwnerAsync() => ProgramManagementServices.SeedAsync(Provider,
            new Member(TenantId, OwnerUserId), member => member.Suspend(
                RbacIds.Member(TenantId, AuthorUserId), "Admin", DateTimeOffset.UtcNow,
                "Leave of absence"));

        public Task ReinstateOwnerAsync() => ProgramManagementServices.SeedAsync(Provider,
            new Member(TenantId, OwnerUserId), member => member.Reinstate(
                RbacIds.Member(TenantId, AuthorUserId), "Admin", DateTimeOffset.UtcNow));

        public async Task<TOut> QueryAsync<TRequest, TOut>(TRequest request)
            where TRequest : IRequest<TOut>
        {
            var result = await Scenario(ApproverUserId).When(request).ExpectSuccess();
            return result.Value;
        }

        public async Task<RequestErrorKind> QueryFailureAsync<TRequest>(TRequest request)
            where TRequest : IRequest<ControlVersionView>
        {
            var result = await Scenario(ApproverUserId).When(request).ExpectFailure();
            return result.Error!.Kind;
        }

        static Result CommandResult(CommandFailure? failure) => failure is null
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict, failure.Message!));
    }

    sealed class AcceptingValidator : IControlApplicabilityReferenceValidator
    {
        public ValueTask<Result> ValidateAsync(Uuid tenantId, ControlDraftContent? content,
            CancellationToken ct = default) => ValueTask.FromResult(Result.Success);
    }
}

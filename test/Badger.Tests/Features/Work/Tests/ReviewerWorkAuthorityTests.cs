using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Fitz.Testing;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Independence.Contracts;
using Badger.Features.Independence.Services;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Readers;
using Badger.Features.Work.Services;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Commands;
using Badger.Features.Commitments.Handlers;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Readers;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.ControlMappings.Handlers;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Handlers;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Handlers;
using Badger.Features.Exports.Commands;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Handlers;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Commands;
using Badger.Features.Policies.Handlers;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Readers;
using Badger.Features.Programs.Authorizers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Handlers;
using Badger.Features.Remediation.Readers;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Handlers;
using Badger.Features.Work.Queries;
using Badger.Tests;
namespace Badger.Tests.Features.Work.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class ReviewerWorkAuthorityTests
{
    [Theory]
    [InlineData("commitment", false)]
    [InlineData("commitment", true)]
    [InlineData("control_assigned", false)]
    [InlineData("control_assigned", true)]
    [InlineData("risk_control_treatment", false)]
    [InlineData("risk_control_treatment", true)]
    [InlineData("policy", false)]
    [InlineData("policy", true)]
    [InlineData("control", false)]
    [InlineData("control", true)]
    [InlineData("finding_closure", false)]
    [InlineData("finding_closure", true)]
    [InlineData("evaluation", false)]
    [InlineData("evaluation", true)]
    [InlineData("operating_plan", false)]
    [InlineData("operating_plan", true)]
    [InlineData("mapping", false)]
    [InlineData("mapping", true)]
    [InlineData("applicability", false)]
    [InlineData("applicability", true)]
    public async Task ShouldDenyGuestWorkQueueAndReviewGivenScopedGuestMembership(
        string kind, bool projected)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(projected);
        var source = await fixture.SeedAsync(kind);

        // Act
        await fixture.ReviewAsync(kind, source, RequestErrorKind.Forbidden);
        var queue = await fixture.Scenario().When(new ListWork(fixture.Operations.TenantId,
            fixture.Operations.ProgramId, "all"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, queue.Error?.Kind);
    }

    [Theory]
    [InlineData(false, "accept")]
    [InlineData(true, "accept")]
    [InlineData(false, "reject")]
    [InlineData(true, "reject")]
    public async Task ShouldDenyRiskCompletionReviewGivenScopedGuestMembership(bool projected,
        string outcome)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(projected);
        var pending = await fixture.SeedAsync("risk_completion");
        var operations = fixture.Operations;
        var command = new ReviewRiskTreatmentActionCompletion(Uuid.CreateVersion4(), operations.TenantId, operations.ProgramId,
            pending.ResourceId!.Value, pending.ActionId!.Value, pending.Revision, outcome, "Reviewed independently.");
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var authorizer = new ProgramManagementAuthorizer(services.GetRequiredService<ITenantMembershipDirectoryReader>(),
            services.GetRequiredService<ITenantActivity>(), services.GetRequiredService<IAccessGrantPermissionAuthorizer>(),
            ProgramManagementServices.ResourceScopes(operations.ProgramId));
        var authorized = await authorizer.AuthorizeAsync(new RequestContext<IProgramManagementRequest>(command,
            ProgramManagementServices.Actor(fixture.GuestUserId)), CancellationToken.None);
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(authorized.Error).Kind);

        // Act
        await PersonalRiskSignoffTransportTests.HttpAsync(fixture.Provider, fixture.GuestUserId, command,
            RequestErrorKind.Forbidden);
        var queue = await fixture.Scenario().When(new ListWork(operations.TenantId,
            operations.ProgramId, "all"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, queue.Error?.Kind);
    }

    [Theory]
    [InlineData(false, "owner")]
    [InlineData(true, "owner")]
    [InlineData(false, "submitter")]
    [InlineData(true, "submitter")]
    public async Task ShouldDenyRiskReviewAssignmentGivenGuestManagerOwnsOrSubmittedAction(bool projected, string role)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(projected);
        fixture.RiskConflictRole = role;
        var pending = await fixture.SeedAsync("risk_completion");
        var operations = fixture.Operations;
        var oversight = await fixture.Scenario(operations.ApproverUserId).When(new ListWork(operations.TenantId,
            operations.ProgramId, "all"), TestContext.Current.CancellationToken).ExpectSuccess();
        var item = Assert.Single(oversight.Value.Items, candidate => candidate.SourceId == pending.Id);

        // Act
        await fixture.Scenario(operations.ApproverUserId).When(new AssignWorkItem(Uuid.CreateVersion4(), operations.TenantId,
            operations.ProgramId, item.WorkItemId, 0, fixture.GuestMemberId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        await fixture.ReviewAsync("risk_completion", pending, RequestErrorKind.Forbidden);
        var mine = await fixture.Scenario().When(new ListWork(operations.TenantId, operations.ProgramId,
            "mine"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);

        // Assert
        Assert.Null(item.AssigneeMemberId);
        Assert.Equal(RequestErrorKind.Forbidden, mine.Error?.Kind);
    }

    [Theory]
    [InlineData("risk_completion")]
    [InlineData("commitment")]
    [InlineData("policy")]
    [InlineData("control")]
    [InlineData("risk_control_treatment")]
    [InlineData("finding_closure")]
    [InlineData("evaluation")]
    [InlineData("operating_plan")]
    [InlineData("mapping")]
    [InlineData("applicability")]
    public async Task ShouldInvalidateDecisionAssignmentGivenGuestLosesSourceManagement(string kind)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(projected: true);
        var pending = await fixture.SeedAsync(kind);
        var before = await fixture.Scenario(fixture.Operations.ApproverUserId).When(new ListWork(
            fixture.Operations.TenantId, fixture.Operations.ProgramId, "unassigned"), TestContext.Current.CancellationToken).ExpectSuccess();
        var item = Assert.Single(before.Value.Items);
        await fixture.Scenario(fixture.Operations.ApproverUserId).When(new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.Operations.TenantId, fixture.Operations.ProgramId, item.WorkItemId, 0,
            fixture.GuestMemberId), TestContext.Current.CancellationToken).ExpectSuccess();
        fixture.Operations.Permissions.Managers.Remove(fixture.GuestMemberId);

        // Act
        await fixture.ReviewAsync(kind, pending, RequestErrorKind.Forbidden);
        var guest = await fixture.Scenario().When(new ListWork(fixture.Operations.TenantId,
            fixture.Operations.ProgramId, "unassigned"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        await fixture.Scenario().When(new GetWorkItem(fixture.Operations.TenantId,
            fixture.Operations.ProgramId, item.WorkItemId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        var manager = await fixture.Scenario(fixture.Operations.ApproverUserId).When(new ListWork(fixture.Operations.TenantId, fixture.Operations.ProgramId,
                "unassigned"), TestContext.Current.CancellationToken).ExpectSuccess();
        await fixture.Scenario(fixture.Operations.ApproverUserId).When(new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.Operations.TenantId, fixture.Operations.ProgramId, item.WorkItemId, 1,
            fixture.GuestMemberId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, guest.Error?.Kind);
        Assert.Null(Assert.Single(manager.Value.Items).AssigneeMemberId);
        Assert.Equal(1, manager.Value.Counts.Total);
    }

    [Fact]
    public async Task ShouldKeepClientReviewerRequirementGivenExplicitGuestManagementGrant()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var authority = scope.ServiceProvider.GetRequiredService<OperatingAuthority>();

        // Act
        var manager = await authority.HoldsAsync(fixture.Operations.TenantId,
            new OperatingHolder(OperatingAuthority.ProgramManagerHolder, fixture.Operations.ProgramId),
            fixture.GuestMemberId, CancellationToken.None);
        var reviewer = await authority.HoldsAsync(fixture.Operations.TenantId,
            new OperatingHolder(OperatingAuthority.ProgramReviewerHolder, fixture.Operations.ProgramId),
            fixture.GuestMemberId, CancellationToken.None);

        // Assert
        Assert.True(manager);
        Assert.False(reviewer);
    }

    [Theory]
    [InlineData("finding_owner")]
    [InlineData("action_owner")]
    [InlineData("completer")]
    public async Task ShouldDenyClosureAndHideWorkGivenGuestManagerInvolvedInRemediation(string role)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(projected: true);
        var operations = fixture.Operations;
        var finding = await WorkTestData.AddActionsAsync(operations,
            role == "action_owner" ? fixture.GuestMemberId : operations.OwnerMemberId,
            operations.Today);
        if (role == "finding_owner")
            finding = await operations.AsAsync(operations.LeadUserId, new ReviseFinding(Uuid.CreateVersion4(),
                operations.TenantId, operations.ProgramId, finding.FindingId, finding.Revision,
                "high", fixture.GuestMemberId, finding.DueOn, "VPN", null, "Owner changed."));
        finding = await operations.AsAsync(role == "completer" ? fixture.GuestUserId :
                role == "action_owner" ? operations.ApproverUserId : operations.OwnerUserId,
            operations.Complete(finding, Assert.Single(finding.CorrectiveActions).ActionId, "Corrected access.", OperationsFixture.FullSupport));
        finding = await WorkTestData.ProposeClosureAsync(operations, operations.LeadUserId, finding.FindingId);
        await fixture.CatchUpAsync();
        var candidate = FindingClosureWork.Candidate(finding)!;

        // Act
        await fixture.ReviewAsync("finding_closure", new Pending(finding.FindingId, finding.Revision,
            finding.ClosureProposal!.ClosureId), RequestErrorKind.Forbidden);
        var guest = await fixture.Scenario().When(new ListWork(operations.TenantId,
            operations.ProgramId, "all"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        await fixture.Scenario().When(new GetWorkItem(operations.TenantId, operations.ProgramId,
            candidate.WorkItemId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        await fixture.Scenario(operations.BackupUserId).When(new AssignWorkItem(Uuid.CreateVersion4(), operations.TenantId,
            operations.ProgramId, candidate.WorkItemId, 0, fixture.GuestMemberId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);

        // Assert
        Assert.Contains(fixture.GuestMemberId, candidate.Excluded);
        Assert.Equal(RequestErrorKind.Forbidden, guest.Error?.Kind);
    }

    sealed record Pending(Uuid Id, long Revision, Uuid? ResourceId = null, Uuid? ActionId = null);

    sealed class Fixture : IAsyncDisposable
    {
        public required OperationsFixture Operations { get; init; }
        public required ServiceProvider Provider { get; init; }
        public required Uuid GuestUserId { get; init; }
        public CassieRepositoryTestDatabase? CassieDatabase { get; init; }
        public Uuid GuestMemberId => Operations.Member(GuestUserId);
        public string? RiskConflictRole { get; set; }

        public static async Task<Fixture> CreateAsync(bool projected = false)
        {
            var database = projected ? await CassieRepositoryTestDatabase.OpenAsync() : null;
            var operations = await OperationsFixture.CreateAsync();
            var guestUserId = Uuid.CreateVersion4();
            var guestMemberId = operations.Member(guestUserId);
            operations.Permissions.Managers.Add(guestMemberId);
            operations.Permissions.Managers.Add(operations.BackupMemberId);
            DomainEvent registered = MemberFacts.Registered(operations.TenantId, guestMemberId,
                guestUserId, "guest", Uuid.CreateVersion4(),
                DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), [operations.ProgramId]);
            registered.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), guestMemberId,
                1, DateTimeOffset.UtcNow));
            var events = operations.Provider.GetRequiredService<IEventStore>();
            await events.AppendAsync(new EventStreamAddress(operations.TenantId.ToString(),
                "rbac-members", guestMemberId.ToString()), 0, [registered]);
            var client = new InMemoryKvClient();
            var provider = ProgramManagementServices.Build(operations.Permissions,
                portia => portia.AddRequestHandler<ReviewControlEvaluationHandler>()
                    .AddRequestHandler<ReviewFindingClosureHandler>()
                    .AddRequestHandler<ReviewPolicyDraftHandler>()
                    .AddRequestHandler<ReviewControlHandler>()
                    .AddRequestHandler<ReviewRiskControlTreatmentHandler>()
                    .AddRequestHandler<ReviewRiskTreatmentActionCompletionHandler>()
                    .AddRequestHandler<ReviewCommitmentDraftHandler>()
                    .AddRequestHandler<ApproveControlOperatingPlanHandler>()
                    .AddRequestHandler<ReviewControlCriterionMappingHandler>()
                    .AddRequestHandler<ReviewCriterionApplicabilityHandler>()
                    .AddRequestHandler<ListWorkHandler>().AddRequestHandler<GetWorkItemHandler>()
                    .AddRequestHandler<AssignWorkItemHandler>(),
                services =>
                {
                    services.AddSingleton(events);
                    services.AddSingleton<IDomainEventReader>((IDomainEventReader)events);
                    services.AddSingleton(operations.Provider.GetRequiredService<IImmutableContentStore>());
                    services.AddScoped<ITenantMembershipDirectoryReader, MembershipDirectory>();
                    services.AddScoped<OperatingAuthority>();
                    services.AddSingleton(new ControlActivationReleaseGate(true));
                    services.AddSingleton(new ControlLifecycleReleaseGate(true));
                    services.AddSingleton<IPolicyDirectoryReader>(operations.Policies);
                    services.AddSingleton<ICommitmentDraftDirectoryReader>(operations.Commitments);
                    services.AddSingleton(operations.Provider.GetRequiredService<IControlDraftDirectoryReader>());
                    services.AddScoped<WorkQueueReader>();
                    services.AddScoped<FindingReader>();
                    services.AddSingleton<ISourceFactResolver>(provider =>
                        new EventStoreSourceFactResolver(provider.GetRequiredService<IDomainEventReader>()));
                    services.AddScoped<ISeparationOfDutiesWaiverProofResolver, SeparationOfDutiesWaiverProofResolver>();
                    services.AddScoped<WorkQueueReadConsistency>();
                    if (projected)
                    {
                        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                            new FitzCommitmentDecisionWorkItemDirectory(client, provider.GetRequiredService<CommitmentReader>()));
                        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                            new FitzPolicyDecisionWorkItemDirectory(client, provider.GetRequiredService<PolicyReader>(), TimeProvider.System));
                        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                            new FitzControlDecisionWorkItemDirectory(client, provider.GetRequiredService<ControlReader>(),
                                provider.GetRequiredService<OperatingAuthority>(), new(true), new(true)));
                        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                            new CassieFindingClosureWorkItemDirectory(database!.Database, provider.GetRequiredService<FindingReader>(), TimeProvider.System));
                        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                            new FitzControlEvaluationWorkItemDirectory(client,
                                provider.GetRequiredService<IImmutableContentStore>()));
                        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                            new FitzControlOperatingPlanWorkItemDirectory(client,
                                provider.GetRequiredService<ControlReader>(),
                                provider.GetRequiredService<IImmutableContentStore>()));
                        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                            new FitzControlMappingWorkItemDirectory(client));
                        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                            new FitzCriterionApplicabilityWorkItemDirectory(client));
                    }
                });
            return new Fixture { Operations = operations, Provider = provider, GuestUserId = guestUserId, CassieDatabase = database };
        }

        public RequestScenario Scenario(Uuid? userId = null) => RequestScenario.For(Provider)
            .GivenActor(ProgramManagementServices.Actor(userId ?? GuestUserId));

        public async Task<Pending> SeedAsync(string kind, long revision = 0)
        {
            var pending = await SeedCoreAsync(kind, revision);
            await CatchUpAsync();
            return pending;
        }

        async Task<Pending> SeedCoreAsync(string kind, long revision)
        {
            if (kind == "risk_completion")
            {
                var riskId = RiskDraft.IdFor(Operations.TenantId, Operations.ProgramId, "R-GUEST");
                var actionId = Uuid.CreateVersion4();
                var submissionId = Uuid.CreateVersion4();
                var evidenceId = Uuid.CreateVersion4();
                var lead = ActorReference.ForMember(Operations.LeadMemberId, "Lead");
                var completionAt = DateTimeOffset.UtcNow;
                await ProgramManagementServices.SeedAsync(Operations.Provider,
                    new RiskDraftRules(Operations.TenantId, riskId), risk => risk.Create(Operations.ProgramId,
                        Uuid.CreateVersion4(), "R-GUEST", new RiskDraftContent("Provider outage",
                            "Provider unavailable", "Requests fail", null), Operations.LeadMemberId,
                        "Lead", completionAt));
                await EvidenceSeeds.OpenAsync(Operations.Provider, Operations.TenantId, Operations.ProgramId, evidenceId, "MFA export", "Upload policy", Operations.OwnerMemberId, Operations.Today.AddDays(5), null, lead, completionAt);
                await EvidenceSeeds.FulfilAsync(Operations.Provider, Operations.TenantId, Operations.ProgramId, evidenceId, Uuid.CreateVersion4(), lead, completionAt);
                await RiskSeeds.AddActionAsync(Operations.Provider, Operations.TenantId, Operations.ProgramId, riskId, actionId, "Enforce MFA", "MFA enforced", "Policy export", Operations.Today.AddDays(9), RiskConflictRole == "owner" ? GuestMemberId : Operations.OwnerMemberId, [evidenceId], lead, completionAt);
                await RiskSeeds.SubmitActionAsync(Operations.Provider, Operations.TenantId, Operations.ProgramId, riskId, actionId, submissionId, "MFA enforced", [evidenceId], RiskConflictRole == "submitter" ? GuestMemberId : Operations.LeadMemberId, RiskConflictRole == "submitter" ? ActorReference.ForMember(GuestMemberId, "Guest") : lead, completionAt);
                return new Pending(submissionId, 2, riskId, actionId);
            }
            if (kind == "commitment")
            {
                var draftId = CommitmentDraft.IdFor(Operations.TenantId, Operations.ProgramId, "service_commitment", "SC-GUEST");
                await ProgramManagementServices.SeedAsync(Operations.Provider,
                    new CommitmentRules(Operations.TenantId, draftId), draft => draft.Create(Operations.ProgramId,
                        Uuid.CreateVersion4(), Uuid.CreateVersion4(), "service_commitment", "SC-GUEST",
                        "Protect customer data", "Security commitment", "MSA 4.1", Operations.LeadMemberId,
                        "Lead", DateTimeOffset.UtcNow));
                await RefreshCommitmentAsync(draftId);
                return new Pending(draftId, 1);
            }
            if (kind == "risk_control_treatment")
            {
                var riskId = RiskDraft.IdFor(Operations.TenantId, Operations.ProgramId, "R-GUEST");
                var treatmentId = Uuid.CreateVersion4();
                await ProgramManagementServices.SeedAsync(Operations.Provider,
                    new RiskDraftRules(Operations.TenantId, riskId), risk => risk.Create(Operations.ProgramId,
                        Uuid.CreateVersion4(), "R-GUEST", new RiskDraftContent("Provider outage",
                            "Provider unavailable", "Requests fail", null), Operations.LeadMemberId,
                        "Lead", DateTimeOffset.UtcNow));
                await RiskSeeds.ProposeTreatmentAsync(Operations.Provider, Operations.TenantId, Operations.ProgramId, riskId, treatmentId, Operations.ControlId, Operations.ControlVersionId, "Control treats the risk.", Operations.LeadMemberId, ActorReference.ForMember(Operations.LeadMemberId, "Lead"), DateTimeOffset.UtcNow);
                return new Pending(treatmentId, 1, riskId);
            }
            if (kind == "policy")
            {
                var policyId = Policy.IdFor(Operations.TenantId, Operations.ProgramId, "POL-GUEST");
                await ProgramManagementServices.SeedAsync(Operations.Provider,
                    new PolicyRules(Operations.TenantId, policyId), policy =>
                    {
                        Assert.True(policy.Create(Operations.ProgramId, Uuid.CreateVersion4(), "POL-GUEST",
                            new PolicyContent("Guest review", "Access", PolicyAudience.CoreSecurity, null, 12,
                                "Body", null, "Security owner", []),
                            ActorReference.ForMember(Operations.LeadMemberId, "Lead"), Operations.LeadMemberId,
                            DateTimeOffset.UtcNow).IsSuccess);
                        return Result.Success;
                    });
                var policy = await ProgramManagementServices.HydrateAsync(Operations.Provider,
                    new PolicyRules(Operations.TenantId, policyId));
                var view = policy.ToView(Operations.Today)!;
                Operations.Policies.Add(new PolicySummaryView(view.TenantId, view.ProgramId, view.PolicyId,
                    view.Identifier, "Guest review", view.Status, view.PendingStatus, view.Revision,
                    view.CurrentVersion, view.CurrentEffectiveFrom, view.NextReviewDueOn, view.ReviewOverdue,
                    view.LastChangedAt));
                return new Pending(policyId, policy.Revision);
            }
            if (kind is "control" or "control_assigned")
            {
                var controlId = ControlDraft.IdFor(Operations.TenantId, Operations.ProgramId, "AC-GUEST");
                var versionId = Uuid.CreateVersion4();
                await ProgramManagementServices.SeedAsync(Operations.Provider,
                    new ControlRules(Operations.TenantId, controlId), control =>
                    {
                        Assert.True(control.Create(Operations.ProgramId, versionId, "AC-GUEST",
                            new ControlDraftContent("Guest review", "Access", "Review access", "Monthly review", ["Signed review"]),
                            Operations.LeadMemberId, "Lead", DateTimeOffset.UtcNow).IsSuccess);
                        if (kind == "control_assigned")
                            Assert.Null(control.AssignResponsibility(new ResponsibilityScope("control", controlId,
                                    control.DraftVersionId, control.Revision), Uuid.CreateVersion4(), GuestMemberId,
                                ResponsibilityType.AssignedReviewer, Operations.LeadMemberId, "Lead", DateTimeOffset.UtcNow,
                                DateTimeOffset.UtcNow.AddMinutes(-1), null, []));
                        return Result.Success;
                    });
                Operations.IncludeControlInDirectory(controlId);
                return new Pending(ControlVersionIds.Initial(controlId), 1, controlId);
            }
            if (kind == "finding_closure")
            {
                var finding = await WorkTestData.AddActionsAsync(Operations, Operations.OwnerMemberId,
                    Operations.Today);
                finding = await Operations.AsAsync(Operations.OwnerUserId, Operations.Complete(finding, Assert.Single(finding.CorrectiveActions).ActionId, "Corrected access.", OperationsFixture.FullSupport));
                finding = await WorkTestData.ProposeClosureAsync(Operations, Operations.LeadUserId, finding.FindingId);
                return new Pending(finding.FindingId, finding.Revision, finding.ClosureProposal!.ClosureId);
            }
            if (kind == "operating_plan")
            {
                var plan = await Operations.ProposeAsync(revision,
                    cadence: revision == 0 ? null : new ControlCadence("recurring", "monthly",
                        Operations.ControlEffectiveFrom.AddDays(1), 5),
                    effectiveFrom: revision == 0 ? null : Operations.ControlEffectiveFrom.AddDays(1));
                return new Pending(plan.PlanVersionId, plan.Revision);
            }
            if (kind == "evaluation")
            {
                var plan = await Operations.GetOrDefineEvaluationPlanAsync();
                var evaluation = await Operations.AsAsync(Operations.OwnerUserId,
                    new StartControlEvaluation(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        Operations.ControlId, plan.PlanVersionId));
                foreach (var step in evaluation.Steps)
                    evaluation = await Operations.AsAsync(Operations.OwnerUserId,
                        new RecordControlEvaluationStep(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                            Operations.ControlId, evaluation.EvaluationId, step.StepId,
                            evaluation.Revision, "met", "Inspected exact items.", step.InspectedItems));
                evaluation = await Operations.AsAsync(Operations.OwnerUserId,
                    new SubmitControlEvaluation(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        Operations.ControlId, evaluation.EvaluationId, evaluation.Revision,
                        [new("design", "effective", "Design meets objective."),
                            new("implementation", "effective", "Operates as designed."),
                            new("evidence_sufficiency", "effective", "Evidence is sufficient.")]));
                return new Pending(evaluation.EvaluationId, evaluation.Revision);
            }
            var edition = Uuid.CreateVersion4();
            var now = DateTimeOffset.UtcNow;
            if (kind == "mapping")
                return new Pending(await MappingSeeds.ProposeMappingAsync(Operations.Provider, Operations.TenantId,
                    Operations.ProgramId, Operations.ControlId, Operations.ControlVersionId, edition, "CC6.1", 0,
                    "Addresses access review.", "Applies to production.", Operations.LeadMemberId, "Lead", now), 1);
            return new Pending(await MappingSeeds.ProposeNotApplicableAsync(Operations.Provider, Operations.TenantId,
                Operations.ProgramId, edition, "CC6.2", 0, "Does not apply to organization.", Operations.LeadMemberId,
                "Lead", now), 1);
        }

        public async Task ReviewAsync(string kind, Pending pending, RequestErrorKind? error = null)
        {
            if (kind == "risk_completion")
            {
                await PersonalRiskSignoffTransportTests.HttpAsync(Provider, GuestUserId,
                    new ReviewRiskTreatmentActionCompletion(Uuid.CreateVersion4(), Operations.TenantId,
                    Operations.ProgramId, pending.ResourceId!.Value, pending.ActionId!.Value,
                    pending.Revision, "accept", "Reviewed independently."), error);
            }
            else if (kind == "commitment")
            {
                await PersonalCommitmentDecisionTransportTests.HttpAsync(Provider, GuestUserId,
                    new ReviewCommitmentDraft(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        pending.Id, pending.Revision, "accept", "Reviewed independently.", "Security lead", "applicable",
                        "supported", SourceVerifiedReference: "MSA 4.1", SourceEvidence: "Signed MSA section 4.1"), error);
                await RefreshCommitmentAsync(pending.Id);
            }
            else if (kind == "risk_control_treatment")
            {
                await PersonalRiskSignoffTransportTests.HttpAsync(Provider, GuestUserId,
                    new ReviewRiskControlTreatment(Uuid.CreateVersion4(), Operations.TenantId,
                    Operations.ProgramId, pending.ResourceId!.Value, pending.Id, pending.Revision,
                    "accept", "Reviewed independently."), error);
            }
            else if (kind == "policy")
            {
                await PersonalPolicyDecisionTransportTests.SendHttpAsync(Provider, GuestUserId,
                    new ReviewPolicyDraft(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        pending.Id, pending.Revision, "accept", "Reviewed independently."), error);
            }
            else if (kind is "control" or "control_assigned")
            {
                await PersonalControlDecisionTransportTests.HttpAsync(Provider, GuestUserId,
                    new ReviewControl(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        pending.ResourceId!.Value, pending.Revision, "accept", "Reviewed independently."), error);
            }
            else if (kind == "finding_closure")
            {
                await PersonalReadinessClosureTransportTests.CloseHttpAsync(Provider, GuestUserId,
                    new ReviewFindingClosure(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId, pending.Id,
                        pending.Revision, pending.ResourceId!.Value, 1, true), error);
            }
            else if (kind == "evaluation")
            {
                await PersonalControlEvaluationTransportTests.HttpAsync(Provider, GuestUserId,
                    new ReviewControlEvaluation(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        Operations.ControlId, pending.Id, pending.Revision, "accepted", "Reviewed independently."), error);
            }
            else if (kind == "operating_plan")
            {
                await PersonalOperatingPlanApprovalTransportTests.HttpAsync(Provider, GuestUserId,
                    new ApproveControlOperatingPlan(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        Operations.ControlId, pending.Revision, pending.Id, "Approved independently."), error);
            }
            else if (kind == "mapping")
            {
                await MappingDecisionTestDispatch.HttpAsync(Provider, GuestUserId,
                    new ReviewControlCriterionMapping(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        pending.Id, pending.Revision, "reject", "Reviewed independently."), error);
            }
            else
            {
                await MappingDecisionTestDispatch.HttpAsync(Provider, GuestUserId,
                    new ReviewCriterionApplicability(Uuid.CreateVersion4(), Operations.TenantId, Operations.ProgramId,
                        pending.Id, pending.Revision, "reject", "Reviewed independently."), error);
            }
            if (kind == "policy")
            {
                var policy = await ProgramManagementServices.HydrateAsync(Operations.Provider,
                    new PolicyRules(Operations.TenantId, pending.Id));
                var view = policy.ToView(Operations.Today)!;
                Operations.Policies.Add(new PolicySummaryView(view.TenantId, view.ProgramId, view.PolicyId,
                    view.Identifier, "Guest review", view.Status, view.PendingStatus, view.Revision,
                    view.CurrentVersion, view.CurrentEffectiveFrom, view.NextReviewDueOn, view.ReviewOverdue,
                    view.LastChangedAt));
            }
            await CatchUpAsync();
        }

        async Task RefreshCommitmentAsync(Uuid draftId)
        {
            var draft = await ProgramManagementServices.HydrateAsync(Operations.Provider,
                new CommitmentRules(Operations.TenantId, draftId));
            Operations.Commitments.Add(new CommitmentDraftView(Operations.TenantId, draft.ProgramId,
                draft.Id, draft.ServiceId, draft.Kind!, draft.Identifier!, draft.Revision,
                draft.AcceptedReviewDecisionId is null ? "draft" : "reviewed", "verified", "verified",
                "applicable", "Statement", "Context", "MSA 4.1", Operations.LeadMemberId, "Lead", DateTimeOffset.UtcNow));
        }

        public async Task CatchUpAsync()
        {
            await using var scope = Provider.CreateAsyncScope();
            var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
            foreach (var directory in scope.ServiceProvider.GetServices<IAccountableWorkItemDirectoryReader>())
            {
                var checkpoint = await directory.LoadCheckpointAsync(Operations.TenantId);
                var pattern = directory.SourcePattern(Operations.TenantId);
                await using var batch = await ((IProjectionStore)directory).BeginAsync(
                    new ProjectionBatchContext(new CheckpointIdentity(directory.ProjectorName, pattern), checkpoint));
                var cursor = checkpoint.Cursor;
                await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
                {
                    await (directory switch
                    {
                        CassieFindingClosureWorkItemDirectory finding => finding.ApplyAsync(record.Event),
                        FitzPolicyDecisionWorkItemDirectory policy => policy.ApplyAsync(record.Event),
                        FitzCommitmentDecisionWorkItemDirectory commitment => commitment.ApplyAsync(record.Event),
                        FitzControlDecisionWorkItemDirectory control => control.ApplyAsync(record.Event),
                        FitzControlEvaluationWorkItemDirectory evaluation => evaluation.ApplyAsync(record.Event),
                        FitzControlOperatingPlanWorkItemDirectory plan => plan.ApplyAsync(record.Event),
                        FitzControlMappingWorkItemDirectory mapping => mapping.ApplyAsync(record.Event),
                        FitzCriterionApplicabilityWorkItemDirectory applicability => applicability.ApplyAsync(record.Event),
                        _ => throw new InvalidOperationException("Unexpected source directory."),
                    });
                    cursor = record.NextCursor;
                }
                await batch.CommitAsync(new ProjectionCheckpoint(cursor));
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Provider.DisposeAsync();
            await Operations.Provider.DisposeAsync();
            if (CassieDatabase is not null)
                await CassieDatabase.DisposeAsync();
        }
    }

    sealed class MembershipDirectory(IAggregateReader reader) : ITenantMembershipDirectoryReader
    {
        public async ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId,
            CancellationToken ct = default)
        {
            var id = Uuid.Parse(tenantId, System.Globalization.CultureInfo.InvariantCulture);
            var member = await reader.HydrateAsync(new Member(id, userId), ct);
            return member.IsRegistered || member.IsDeprovisioned
                ? new TenantMembershipView(userId, id, member.Affiliation!, member.IsSuspended,
                    IsDeprovisioned: member.IsDeprovisioned)
                : null;
        }

        public async ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId,
            CancellationToken ct = default) => await GetAsync(tenantId, userId, ct) is
            { IsSuspended: false, IsDeprovisioned: false };

        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit,
            string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}

using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
using Badger.Features.Work.Rules;
using Badger.Features.Work.Services;
using Badger.Features.Workforce.Rules;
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
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Handlers;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Handlers;
using Badger.Features.Work.Queries;
using Badger.Features.Workforce.Models;
using Badger.Tests;
namespace Badger.Tests.Features.Work.Tests;

public sealed class TrainingWorkAuthorityTests
{
    [Fact]
    public async Task ShouldRouteRecordingWorkToManagerGivenCorrelatedAudienceMemberCannotRecordCompletion()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var request = fixture.Completion();

        // Act
        await fixture.Scenario(fixture.LearnerUserId).When(request, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        var owner = await fixture.QueueAsync(fixture.OwnerUserId);
        var learner = await fixture.QueueAsync(fixture.LearnerUserId);
        var item = Assert.Single(owner.Items);
        var detail = await fixture.Scenario(fixture.OwnerUserId).When(new GetWorkItem(
            fixture.TenantId, fixture.ProgramId, item.WorkItemId), TestContext.Current.CancellationToken).ExpectSuccess();
        await fixture.Scenario(fixture.LearnerUserId).When(new GetWorkItem(
            fixture.TenantId, fixture.ProgramId, item.WorkItemId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);

        // Assert
        Assert.Equal(item, detail.Value.Item);
        Assert.Equal(PolicyCampaignWork.TrainingCompletion, item.Kind);
        Assert.Equal("record_completion", item.NextAction);
        Assert.Equal(fixture.OwnerMemberId, item.AssigneeMemberId);
        Assert.Empty(learner.Items);
        Assert.Equal(new WorkCountsView(0, 0, 0, 0), learner.Counts);
    }

    [Fact]
    public async Task ShouldRemoveRecordingWorkGivenManagerRecordsActualSourceCompletion()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var before = await fixture.QueueAsync(fixture.OwnerUserId);

        // Act
        var completion = await fixture.RecordCompletionAsync(fixture.OwnerUserId);
        await fixture.CatchUpAsync();
        var after = await fixture.QueueAsync(fixture.OwnerUserId);

        // Assert
        Assert.Single(before.Items);
        Assert.Equal(fixture.PersonId, completion.PersonId);
        Assert.Equal("manual", completion.Source);
        Assert.Empty(after.Items);
        Assert.Equal(new WorkCountsView(0, 0, 0, 0), after.Counts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldExposeUnassignedRecordingWorkGivenOwnerAuthorityRemoved(bool deprovision)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        if (deprovision)
            await ProgramManagementServices.SeedAsync(fixture.Provider,
                new Member(fixture.TenantId, fixture.OwnerUserId), member => member.Deprovision(
                    fixture.OtherManagerMemberId, "Other manager", DateTimeOffset.UtcNow, "Left."));
        else
            fixture.Permissions.Managers.Remove(fixture.OwnerMemberId);

        // Act
        var queue = await fixture.QueueAsync(fixture.OtherManagerUserId, "unassigned");

        // Assert
        var item = Assert.Single(queue.Items);
        Assert.Null(item.AssigneeMemberId);
        Assert.Equal("record_completion", item.NextAction);
        Assert.Equal(1, queue.Counts.Total);
    }

    [Fact]
    public async Task ShouldRejectTrainingAssignmentGivenAudienceMemberLacksSourceRecordingAuthority()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var queue = await fixture.QueueAsync(fixture.OwnerUserId, "all");
        var item = Assert.Single(queue.Items);

        // Act
        var result = await fixture.Scenario(fixture.OwnerUserId).When(new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0, fixture.LearnerMemberId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);

        // Assert
        Assert.Contains("source workflow", result.Error!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ShouldDelegateRecordingToAnotherManagerGivenCurrentSourcePermission()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var item = Assert.Single((await fixture.QueueAsync(fixture.OwnerUserId)).Items);

        // Act
        var assigned = await fixture.Scenario(fixture.OwnerUserId).When(new DelegateWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0,
            fixture.OtherManagerMemberId, "Another manager reviews the proof."), TestContext.Current.CancellationToken).ExpectSuccess();
        var delegated = await fixture.QueueAsync(fixture.OtherManagerUserId);
        await fixture.RecordCompletionAsync(fixture.OtherManagerUserId);
        await fixture.CatchUpAsync();
        var after = await fixture.QueueAsync(fixture.OtherManagerUserId);

        // Assert
        Assert.Equal(fixture.OtherManagerMemberId, assigned.Value.Item.AssigneeMemberId);
        Assert.Equal(item.WorkItemId, Assert.Single(delegated.Items).WorkItemId);
        Assert.Empty(after.Items);
    }

    [Fact]
    public async Task ShouldPreservePersonalPolicyAcknowledgementGivenCorrelatedAudienceMember()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("policy");
        var before = await fixture.QueueAsync(fixture.LearnerUserId);
        var item = Assert.Single(before.Items);

        // Act
        var recorded = await fixture.AcknowledgeHttpAsync(fixture.Acknowledgement(), fixture.LearnerUserId);
        await fixture.CatchUpAsync();
        var after = await fixture.QueueAsync(fixture.LearnerUserId);

        // Assert
        Assert.Equal("acknowledge", item.NextAction);
        Assert.Equal(fixture.LearnerMemberId, item.AssigneeMemberId);
        Assert.False((await fixture.AppliedAcknowledgementAsync(recorded)).RecordedOnBehalf);
        Assert.Empty(after.Items);
    }

    [Fact]
    public async Task ShouldPreservePersonalAcknowledgementAndClaimContractGivenRetainedAttestHistory()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("policy");
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.TenantId,
            fixture.LearnerUserId, revoked: true);
        var before = await fixture.QueueAsync(fixture.LearnerUserId);
        var item = Assert.Single(before.Items);

        // Act
        await fixture.Scenario(fixture.LearnerUserId).When(new GetWorkItem(fixture.TenantId,
            fixture.ProgramId, item.WorkItemId), TestContext.Current.CancellationToken).ExpectSuccess();
        var claim = await fixture.Scenario(fixture.LearnerUserId).When(new ClaimWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        var recorded = await fixture.AcknowledgeHttpAsync(fixture.Acknowledgement(), fixture.LearnerUserId);
        await fixture.CatchUpAsync();
        var after = await fixture.QueueAsync(fixture.LearnerUserId);

        // Assert
        Assert.Equal("acknowledge", item.NextAction);
        Assert.Equal(fixture.LearnerMemberId, item.AssigneeMemberId);
        Assert.Equal(1, before.Counts.Total);
        Assert.Contains("Only team work", claim.Error!.Message, StringComparison.Ordinal);
        Assert.False((await fixture.AppliedAcknowledgementAsync(recorded)).RecordedOnBehalf);
        Assert.Empty(after.Items);
    }

    [Fact]
    public async Task ShouldPreservePolicyOrphanGivenStillCorrelatedDeprovisionedAudienceMember()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("policy");
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new Member(fixture.TenantId, fixture.LearnerUserId), member => member.Deprovision(
                fixture.OwnerMemberId, "Owner", DateTimeOffset.UtcNow, "Left the organization."));

        // Act
        var orphan = await fixture.QueueAsync(fixture.OwnerUserId, "all");
        await fixture.AcknowledgeHttpAsync(fixture.Acknowledgement(), fixture.OwnerUserId, RequestErrorKind.Forbidden);

        // Assert
        var item = Assert.Single(orphan.Items);
        Assert.Null(item.AssigneeMemberId);
        Assert.Equal("acknowledge", item.NextAction);
        Assert.Equal(new OperatingHolder(OperatingAuthority.MemberHolder, fixture.LearnerMemberId),
            item.Responsible);
    }

    [Fact]
    public async Task ShouldHideOnBehalfRecordingGivenCampaignOwnerLacksSourceAuthority()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("policy", correlated: false);
        var previous = Assert.Single((await fixture.QueueAsync(fixture.OwnerUserId)).Items);
        fixture.Permissions.Managers.Remove(fixture.OwnerMemberId);

        // Act
        await fixture.AcknowledgeHttpAsync(fixture.Acknowledgement(), fixture.OwnerUserId, RequestErrorKind.NotFound);
        var owner = await fixture.QueueAsync(fixture.OwnerUserId);
        var manager = await fixture.QueueAsync(fixture.OtherManagerUserId, "unassigned");
        await fixture.Scenario(fixture.OwnerUserId).When(new GetWorkItem(
            fixture.TenantId, fixture.ProgramId, previous.WorkItemId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
        var detail = await fixture.Scenario(fixture.OtherManagerUserId).When(new GetWorkItem(
            fixture.TenantId, fixture.ProgramId, previous.WorkItemId), TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        Assert.Null(detail.Value.Item.AssigneeMemberId);
        Assert.Empty(owner.Items);
        var item = Assert.Single(manager.Items);
        Assert.Null(item.AssigneeMemberId);
        Assert.Equal("record_acknowledgement", item.NextAction);
        Assert.Equal(1, manager.Counts.Total);
    }

    [Fact]
    public async Task ShouldRemoveOnBehalfRecordingGivenEligibleManagerRecordsSourceAcknowledgement()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("policy", correlated: false);
        var item = Assert.Single((await fixture.QueueAsync(fixture.OwnerUserId)).Items);

        // Act
        var recorded = await fixture.AcknowledgeHttpAsync(fixture.Acknowledgement(), fixture.OwnerUserId);
        await fixture.CatchUpAsync();
        var after = await fixture.QueueAsync(fixture.OwnerUserId);

        // Assert
        Assert.Equal("record_acknowledgement", item.NextAction);
        Assert.True((await fixture.AppliedAcknowledgementAsync(recorded)).RecordedOnBehalf);
        Assert.Empty(after.Items);
        Assert.Equal(new WorkCountsView(0, 0, 0, 0), after.Counts);
    }

    [Fact]
    public async Task ShouldRejectOnBehalfAssignmentGivenAssigneeLacksSourceRecordingAuthority()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("policy", correlated: false);
        var item = Assert.Single((await fixture.QueueAsync(fixture.OwnerUserId)).Items);

        // Act
        var result = await fixture.Scenario(fixture.OwnerUserId).When(new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0, fixture.LearnerMemberId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);

        // Assert
        Assert.Contains("source workflow", result.Error!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("training")]
    [InlineData("policy")]
    public async Task ShouldDenyGuestWorkQueueAndRecordingGivenScopedGuestMembership(string kind)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(kind, correlated: false,
            ownerAffiliation: "guest");

        // Act
        var queue = await fixture.Scenario(fixture.OwnerUserId).When(new ListWork(
            fixture.TenantId, fixture.ProgramId, "mine"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        if (kind == "training")
            await fixture.Scenario(fixture.OwnerUserId).When(fixture.Completion(), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        else
            await fixture.AcknowledgeHttpAsync(fixture.Acknowledgement(),
                fixture.OwnerUserId, RequestErrorKind.Forbidden);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, queue.Error?.Kind);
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

    sealed class Fixture : IAsyncDisposable
    {
        public required ServiceProvider Provider { get; init; }
        public required OperationsFixture.ManagerPermissions Permissions { get; init; }
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ProgramId { get; } = Uuid.CreateVersion4();
        public Uuid CampaignId { get; } = Uuid.CreateVersion4();
        public Uuid PersonId { get; } = Uuid.CreateVersion4();
        public Uuid OwnerUserId { get; } = Uuid.CreateVersion4();
        public Uuid LearnerUserId { get; } = Uuid.CreateVersion4();
        public Uuid OtherManagerUserId { get; } = Uuid.CreateVersion4();
        public Uuid OwnerMemberId => RbacIds.Member(TenantId, OwnerUserId);
        public Uuid LearnerMemberId => RbacIds.Member(TenantId, LearnerUserId);
        public Uuid OtherManagerMemberId => RbacIds.Member(TenantId, OtherManagerUserId);
        public DateOnly Today { get; } = DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime);

        public static async Task<Fixture> CreateAsync(string kind = "training", bool correlated = true,
            string ownerAffiliation = "client_personnel")
        {
            var permissions = new OperationsFixture.ManagerPermissions();
            var client = new InMemoryKvClient();
            var provider = ProgramManagementServices.Build(permissions, portia => portia
                    .AddRequestHandler<RecordTrainingCompletionHandler>()
                    .AddRequestHandler<AcknowledgePolicyHandler>()
                    .AddRequestHandler<ListWorkHandler>()
                    .AddRequestHandler<GetWorkItemHandler>()
                    .AddRequestHandler<AssignWorkItemHandler>()
                    .AddRequestHandler<ClaimWorkItemHandler>()
                    .AddRequestHandler<DelegateWorkItemHandler>(),
                services =>
                {
                    services.AddScoped<ClientManagementIndependenceGuard>();
                    services.AddScoped<PolicyAcknowledgementRecorderGuard>();
                    services.AddScoped<CampaignSource>();
                    services.AddScoped<PolicyParticipantAdmission>();
                    services.AddScoped<ITenantMembershipDirectoryReader, MembershipDirectory>();
                    services.AddScoped<OperatingAuthority>();
                    services.AddScoped<WorkQueueReader>();
                    services.AddScoped<WorkQueueReadConsistency>();
                    services.AddSingleton<IDomainEventReader>(provider =>
                        (IDomainEventReader)provider.GetRequiredService<IEventStore>());
                    services.AddScoped<FitzPolicyCampaignWorkItemDirectory>(provider => new(client,
                        provider.GetRequiredService<IAggregateReader>(),
                        provider.GetRequiredService<IImmutableContentStore>()));
                    services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
                        provider.GetRequiredService<FitzPolicyCampaignWorkItemDirectory>());
                });
            var fixture = new Fixture { Provider = provider, Permissions = permissions };
            permissions.Managers.UnionWith([fixture.OwnerMemberId, fixture.OtherManagerMemberId]);
            foreach (var user in new[] { fixture.OwnerUserId, fixture.OtherManagerUserId,
                         fixture.LearnerUserId })
            {
                if (user == fixture.OwnerUserId && ownerAffiliation == "guest")
                {
                    DomainEvent registered = MemberFacts.Registered(fixture.TenantId,
                        fixture.OwnerMemberId, user, ownerAffiliation, Uuid.CreateVersion4(),
                        DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), [fixture.ProgramId]);
                    registered.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(),
                        fixture.OwnerMemberId, 1, DateTimeOffset.UtcNow));
                    await provider.GetRequiredService<IEventStore>().AppendAsync(
                        new EventStreamAddress(fixture.TenantId.ToString(), "rbac-members",
                            fixture.OwnerMemberId.ToString()), 0, [registered]);
                }
                else
                    await ProgramManagementServices.SeedAsync(provider, new Member(fixture.TenantId,
                        user), member => member.Register(ownerAffiliation == "firm_staff" &&
                            user == fixture.OwnerUserId ? ownerAffiliation : "client_personnel"));
            }
            var now = DateTimeOffset.UtcNow;
            var actor = ActorReference.ForMember(fixture.OwnerMemberId, "Campaign owner");
            await ProgramManagementServices.SeedAsync(provider, new PersonRules(fixture.TenantId,
                fixture.PersonId), person =>
                {
                    Assert.True(person.Record("Learner", null, actor, now).IsSuccess);
                    return Result.Success;
                });
            if (correlated)
                await PersonLinkProcess.LinkAsync(provider, fixture.TenantId, fixture.PersonId, fixture.LearnerUserId,
                    TestContext.Current.CancellationToken);
            var audience = new RosterAudience(new Dictionary<Uuid, RosterMatch>
            {
                [fixture.PersonId] = new(fixture.PersonId, "Learner", "employee", "Engineering",
                    fixture.Today.AddYears(-1)),
            }, new HashSet<Uuid> { fixture.PersonId });
            await CampaignSeed.LaunchAsync(provider, fixture.TenantId, fixture.ProgramId, fixture.CampaignId,
                new CampaignSubject(kind, Uuid.CreateVersion4(), "SEC-1", "Security awareness",
                    1, "subject-hash"), PolicyAudience.CoreSecurity, [], Uuid.CreateVersion4(),
                new string('e', 64), audience, fixture.Today, "Collect attributable evidence.",
                actor, fixture.OwnerMemberId, now);
            await fixture.CatchUpAsync();
            return fixture;
        }

        public RecordTrainingCompletion Completion() => new(Uuid.CreateVersion4(), TenantId, ProgramId, CampaignId,
            PersonId, 1, Today, "manual", "certificate/security-awareness.pdf", 1);

        public AcknowledgePolicy Acknowledgement() => new(Uuid.CreateVersion4(), TenantId, ProgramId, CampaignId,
            PersonId, 1, "subject-hash", PolicyDistributionCampaign.DefaultAcknowledgementText, 1);

        /// <summary>Admits the completion on the campaign and applies it to the participant, as the process would.</summary>
        public async Task<CampaignCompletionView> RecordCompletionAsync(Uuid userId)
        {
            var request = Completion();
            var admitted = await Scenario(userId).When(request).ExpectSuccess();
            var applied = await CampaignSeed.ApplyAdmittedAsync(Provider, TenantId, CampaignId, PersonId,
                admitted.Value.OperationId, CampaignParticipantResultKind.TrainingCompletion);
            Assert.True(applied.IsSuccess, applied.Error?.Message);
            var participant = await CampaignSeed.ParticipantAsync(Provider, TenantId, CampaignId, PersonId);
            return CampaignState.ViewOf(participant.Completion!);
        }

        /// <summary>The acknowledgement the participant applied for an admitted command.</summary>
        public async Task<PolicyAcknowledgementRecorded> AppliedAcknowledgementAsync(
            Result<OperationAcceptedResponse> admitted)
        {
            var participant = await CampaignSeed.ParticipantAsync(Provider, TenantId, CampaignId, PersonId);
            return participant.Acknowledgement ?? throw new InvalidOperationException(
                $"No acknowledgement was applied for {admitted.Value.OperationId}.");
        }

        /// <summary>Dispatches the personal request; a successful admission is applied to the participant at once.</summary>
        public async Task<Result<OperationAcceptedResponse>> AcknowledgeHttpAsync(AcknowledgePolicy request, Uuid userId,
            RequestErrorKind? expectedFailure = null)
        {
            await using var scope = Provider.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
                new RequestDispatchContext(ProgramManagementServices.Actor(userId),
                    new HttpInvocation("PUT", "/synthetic/policy-acknowledgement", "/synthetic/policy-acknowledgement", "synthetic")),
                CancellationToken.None);
            if (expectedFailure is { } error)
            {
                Assert.Equal(error, result.Error?.Kind);
                return result;
            }

            Assert.True(result.IsSuccess, result.Error?.Message);
            var applied = await CampaignSeed.ApplyAdmittedAsync(Provider, TenantId, CampaignId, PersonId,
                result.Value.OperationId, CampaignParticipantResultKind.PolicyAcknowledgement);
            Assert.True(applied.IsSuccess, applied.Error?.Message);
            return result;
        }

        public RequestScenario Scenario(Uuid userId) => RequestScenario.For(Provider)
            .GivenActor(ProgramManagementServices.Actor(userId));

        public async Task<WorkQueueView> QueueAsync(Uuid userId, string scope = "mine")
        {
            // The directory reads the whole tenant stream set, so any committed event must be projected first.
            await CatchUpAsync();
            return (await Scenario(userId).When(new ListWork(TenantId, ProgramId, scope))
                .ExpectSuccess()).Value;
        }

        public async Task CatchUpAsync()
        {
            await using var scope = Provider.CreateAsyncScope();
            var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
            var directory = scope.ServiceProvider.GetRequiredService<FitzPolicyCampaignWorkItemDirectory>();
            var checkpoint = await directory.LoadCheckpointAsync(TenantId);
            var pattern = directory.SourcePattern(TenantId);
            await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
                new CheckpointIdentity(FitzPolicyCampaignWorkItemDirectory.ProjectorName, pattern), checkpoint));
            var cursor = checkpoint.Cursor;
            await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
            {
                await directory.ApplyAsync(record.Event);
                cursor = record.NextCursor;
            }
            await batch.CommitAsync(new ProjectionCheckpoint(cursor));
        }

        public ValueTask DisposeAsync() => Provider.DisposeAsync();
    }
}

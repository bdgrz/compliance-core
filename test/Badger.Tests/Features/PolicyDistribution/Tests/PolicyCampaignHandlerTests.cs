using Badger.Tests.Testing;
using Cntryl.Fitz.Extensions;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Workforce.Projections;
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
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Processes.Tests;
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
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Commands;
using Badger.Features.Policies.Handlers;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Queries;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Handlers;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Models;
using Badger.Tests;
namespace Badger.Tests.Features.PolicyDistribution.Tests;

public sealed class PolicyCampaignHandlerTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public async Task ShouldRejectSuccessorApprovalGivenUnprojectedPredecessorCampaign()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var predecessor = await fixture.ApprovePolicyAsync();
        var successor = await fixture.Scenario(fixture.AuthorUserId)
            .When(new ProposePolicySuccessor(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                predecessor.PolicyId, 1, predecessor.Content with { Title = "Successor" }), TestContext.Current.CancellationToken).ExpectSuccess();
        var review = await PersonalPolicyDecisionTransportTests.SendHttpAsync(fixture.Provider, fixture.ReviewerUserId, new ReviewPolicyDraft(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                predecessor.PolicyId, successor.Value.Revision, "accept", "Reviewed"));
        var preview = await fixture.Scenario(fixture.ManagerUserId)
            .When(new PreviewPolicyImpact(fixture.TenantId, fixture.ProgramId,
                predecessor.PolicyId, successor.Value.Revision), TestContext.Current.CancellationToken).ExpectSuccess();
        var campaign = await fixture.LaunchAsync(predecessor);

        // Act
        var approval = await PersonalPolicyDecisionTransportTests.SendHttpAsync(fixture.Provider, fixture.ManagerUserId, new ApprovePolicy(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, predecessor.PolicyId,
                successor.Value.Revision, review.Value.DecisionId,
                new DateOnly(2026, 11, 1), true, "Approved", preview.Value.Digest), RequestErrorKind.Conflict);
        var retained = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new PolicyRules(fixture.TenantId, predecessor.PolicyId));

        // Assert
        Assert.True(approval.Error!.IsTransient);
        Assert.Equal(1, retained.CurrentVersion!.Version);
        Assert.NotNull(retained.DraftContent);

        // Act: the projector catches up; an old digest still cannot acknowledge the new impact.
        await fixture.ProjectCampaignsAsync();
        await PersonalPolicyDecisionTransportTests.SendHttpAsync(fixture.Provider, fixture.ManagerUserId, new ApprovePolicy(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, predecessor.PolicyId,
                successor.Value.Revision, review.Value.DecisionId,
                new DateOnly(2026, 11, 1), true, "Approved", preview.Value.Digest), RequestErrorKind.Conflict);
        var refreshed = await fixture.Scenario(fixture.ManagerUserId)
            .When(new PreviewPolicyImpact(fixture.TenantId, fixture.ProgramId,
                predecessor.PolicyId, successor.Value.Revision), TestContext.Current.CancellationToken).ExpectSuccess();
        var approved = await PersonalPolicyDecisionTransportTests.SendHttpAsync(fixture.Provider, fixture.ManagerUserId, new ApprovePolicy(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, predecessor.PolicyId,
                successor.Value.Revision, review.Value.DecisionId,
                new DateOnly(2026, 11, 1), true, "Approved", refreshed.Value.Digest));

        // Assert
        Assert.Equal([campaign.CampaignId], refreshed.Value.AffectedCampaignIds);
        Assert.Equal(2, approved.Value.Version);
    }

    [Fact]
    public async Task ShouldApproveExactVersionAndLaunchFrozenAudienceGivenIndependentMembers()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();

        // Act
        var version = await fixture.ApprovePolicyAsync();
        var campaign = await fixture.LaunchAsync(version);

        // Assert
        Assert.Equal(1, version.Version);
        Assert.Equal(2, campaign.AudienceCount);
        var view = await fixture.Scenario(fixture.MemberUserId)
            .When(new GetCampaign(fixture.TenantId, fixture.ProgramId, campaign.CampaignId), TestContext.Current.CancellationToken).ExpectSuccess();
        Assert.Equal(version.ContentSha256, view.Value.Subject.ContentSha256);
        Assert.Equal(fixture.RosterSnapshotId, view.Value.RosterSnapshotId);
        Assert.Equal(2, view.Value.Totals.Pending);
    }

    [Fact]
    public async Task ShouldAttributePersonalAndRecordedAcknowledgementsGivenMemberAndNonMember()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var version = await fixture.ApprovePolicyAsync();
        var campaign = await fixture.LaunchAsync(version);

        // Act
        var memberForOther = await fixture.AcknowledgeHttpAsync(fixture.Acknowledge(campaign.CampaignId, fixture.NonMemberPersonId, version), fixture.MemberUserId, RequestErrorKind.NotFound);
        var managerForMember = await fixture.AcknowledgeHttpAsync(fixture.Acknowledge(campaign.CampaignId, fixture.MemberPersonId, version), fixture.ManagerUserId, RequestErrorKind.Forbidden);
        var personal = await fixture.AcknowledgeHttpAsync(fixture.Acknowledge(campaign.CampaignId, fixture.MemberPersonId, version), fixture.MemberUserId);
        var recorded = await fixture.AcknowledgeHttpAsync(fixture.Acknowledge(campaign.CampaignId, fixture.NonMemberPersonId, version, 2), fixture.ManagerUserId);
        var wrongVersion = await fixture.AcknowledgeHttpAsync(fixture.Acknowledge(campaign.CampaignId, fixture.MemberPersonId, version, 3) with
        {
            PolicyVersion = 2,
        }, fixture.MemberUserId, RequestErrorKind.Conflict);
        var personalFact = await fixture.AppliedAcknowledgementAsync(campaign.CampaignId, fixture.MemberPersonId);
        var recordedFact = await fixture.AppliedAcknowledgementAsync(campaign.CampaignId, fixture.NonMemberPersonId);

        // Assert
        Assert.False(memberForOther.IsSuccess);
        Assert.False(managerForMember.IsSuccess);
        Assert.False(wrongVersion.IsSuccess);
        Assert.True(personal.IsSuccess);
        Assert.True(recorded.IsSuccess);
        Assert.False(personalFact.RecordedOnBehalf);
        Assert.Equal(fixture.MemberPersonId.ToString(), personalFact.Performer.Id);
        Assert.True(recordedFact.RecordedOnBehalf);
        Assert.Equal("workforce_person", recordedFact.Performer.Kind);
        Assert.Equal(RbacIds.Member(fixture.TenantId, fixture.ManagerUserId).ToString(),
            recordedFact.Recorder.Id);
        var totals = (await fixture.Scenario(fixture.MemberUserId)
            .When(new GetCampaign(fixture.TenantId, fixture.ProgramId, campaign.CampaignId,
                DateOnly.FromDateTime(Now.UtcDateTime).AddDays(1)), TestContext.Current.CancellationToken).ExpectSuccess()).Value.Totals;
        Assert.Equal(2, totals.Satisfied);
    }

    [Fact]
    public async Task ShouldNotDiscloseAudienceMembershipGivenMemberAcknowledgingForOthers()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var version = await fixture.ApprovePolicyAsync();
        var campaign = await fixture.LaunchAsync(version);

        // Act
        var inAudience = await fixture.AcknowledgeHttpAsync(fixture.Acknowledge(campaign.CampaignId, fixture.NonMemberPersonId, version), fixture.MemberUserId, RequestErrorKind.NotFound);
        var outsideAudience = await fixture.AcknowledgeHttpAsync(fixture.Acknowledge(campaign.CampaignId, Uuid.CreateVersion4(), version), fixture.MemberUserId, RequestErrorKind.NotFound);

        // Assert
        Assert.Equal(outsideAudience.Error!.Message, inAudience.Error!.Message);
    }

    [Fact]
    public async Task ShouldRestrictPersonDetailAndWaiversGivenReadOnlyMember()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var version = await fixture.ApprovePolicyAsync();
        var campaign = await fixture.LaunchAsync(version);
        var expires = DateOnly.FromDateTime(Now.UtcDateTime).AddMonths(3);

        // Act
        await fixture.Scenario(fixture.MemberUserId)
            .When(new ListCampaignParticipants(fixture.TenantId, fixture.ProgramId,
                campaign.CampaignId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        await fixture.Scenario(fixture.MemberUserId)
            .When(new ApproveCampaignWaiver(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                campaign.CampaignId, fixture.NonMemberPersonId, "Leave", expires, 1), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        var waiver = await PersonalPolicyDecisionTransportTests.SendHttpAsync(fixture.Provider, fixture.ManagerUserId,
            new ApproveCampaignWaiver(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                campaign.CampaignId, fixture.NonMemberPersonId, "Extended leave", expires, 1));
        var applied = await CampaignSeed.ApplyAdmittedAsync(fixture.Provider, fixture.TenantId, campaign.CampaignId,
            fixture.NonMemberPersonId, waiver.Value.OperationId, CampaignParticipantResultKind.Waiver);
        var people = await fixture.Scenario(fixture.ManagerUserId)
            .When(new ListCampaignParticipants(fixture.TenantId, fixture.ProgramId,
                campaign.CampaignId, State: "excepted"), TestContext.Current.CancellationToken).ExpectSuccess();
        await fixture.Scenario(fixture.ManagerUserId)
            .When(new GetCampaign(fixture.TenantId, Uuid.CreateVersion4(), campaign.CampaignId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);

        // Assert
        Assert.True(applied.IsSuccess, applied.Error?.Message);
        var excepted = Assert.Single(people.Value.Items);
        Assert.Equal(fixture.NonMemberPersonId, excepted.PersonId);
        Assert.Equal(expires, excepted.Waiver!.ExpiresOn);
    }

    [Fact]
    public async Task ShouldRejectLaunchGivenSupersededVersionOrMissingRoster()
    {
        // Arrange
        var fixture = await Fixture.CreateAsync();
        var version = await fixture.ApprovePolicyAsync();

        // Act
        await fixture.Scenario(fixture.ManagerUserId)
            .When(new LaunchPolicyCampaign(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, version.PolicyId,
                2, fixture.RosterSnapshotId, DateOnly.FromDateTime(Now.UtcDateTime).AddDays(30)), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
        await fixture.Scenario(fixture.ManagerUserId)
            .When(new LaunchPolicyCampaign(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, version.PolicyId,
                1, Uuid.CreateVersion4(), DateOnly.FromDateTime(Now.UtcDateTime).AddDays(30)), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);

        // Assert
        Assert.Equal("approved", version.Status);
    }

    internal sealed class Fixture
    {
        public required ServiceProvider Provider { get; init; }
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ProgramId { get; } = Uuid.CreateVersion4();
        public Uuid AuthorUserId { get; } = Uuid.CreateVersion4();
        public Uuid ReviewerUserId { get; } = Uuid.CreateVersion4();
        public Uuid ManagerUserId { get; } = Uuid.CreateVersion4();
        public Uuid MemberUserId { get; } = Uuid.CreateVersion4();
        public Uuid MemberPersonId { get; } = Uuid.CreateVersion4();
        public Uuid NonMemberPersonId { get; } = Uuid.CreateVersion4();
        public Uuid RosterSnapshotId { get; } = Uuid.CreateVersion4();

        public static async Task<Fixture> CreateAsync()
        {
            var managers = new HashSet<Uuid>();
            var provider = ProgramManagementServices.Build(new ManagerPermissions(managers),
                portia => portia.AddRequestHandler<CreatePolicyDraftHandler>()
                    .AddRequestHandler<ProposePolicySuccessorHandler>()
                    .AddRequestHandler<PreviewPolicyImpactHandler>()
                    .AddRequestHandler<ReviewPolicyDraftHandler>()
                    .AddRequestHandler<ApprovePolicyHandler>()
                    .AddRequestHandler<LaunchPolicyCampaignHandler>()
                    .AddRequestHandler<AcknowledgePolicyHandler>()
                    .AddRequestHandler<ApproveCampaignWaiverHandler>()
                    .AddRequestHandler<GetCampaignHandler>()
                    .AddRequestHandler<ListCampaignParticipantsHandler>(),
                services => services.AddScoped<PolicyImpactService>()
                    .AddScoped<ClientManagementIndependenceGuard>()
                    .AddScoped<PolicyAcknowledgementRecorderGuard>()
                    .AddScoped<CampaignSource>()
                    .AddScoped<CampaignLaunch>()
                    .AddScoped<PolicyParticipantAdmission>()
                    .AddSingleton<IDomainEventReader>(provider =>
                        (IDomainEventReader)provider.GetRequiredService<IEventStore>())
                    .AddSingleton<ICampaignDirectoryReader>(
                        new FitzCampaignDirectory(new InMemoryKvClient())));
            var fixture = new Fixture { Provider = provider };
            managers.UnionWith([fixture.AuthorUserId, fixture.ReviewerUserId,
                fixture.ManagerUserId]);
            var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Admin");
            var member = new PersonView(fixture.TenantId, fixture.MemberPersonId, 2, "Mia Member",
                null, "manual", actor, Now, fixture.MemberUserId);
            var outsider = new PersonView(fixture.TenantId, fixture.NonMemberPersonId, 1,
                "Nate Nonmember", null, "manual", actor, Now);
            await ProgramManagementServices.SeedAsync(provider,
                new PersonRules(fixture.TenantId, fixture.MemberPersonId), person =>
                {
                    Assert.True(person.Record(member.DisplayName, null, actor, Now).IsSuccess);
                    return Command(person.CorrelateMembership(1, fixture.MemberUserId, actor, Now));
                });
            var rows = WorkforceRosterSnapshotContent.Rows([member, outsider],
                [Job(fixture.TenantId, member.PersonId, "E-1"),
                    Job(fixture.TenantId, outsider.PersonId, "E-2")]);
            var digest = PopulationContentIdentity.Compute(WorkforceRosterSnapshotContent.Kind,
                rows).Value;
            await ProgramManagementServices.SeedAsync(provider,
                new PopulationSnapshot(fixture.TenantId, fixture.RosterSnapshotId), snapshot =>
                    snapshot.Freeze(fixture.RosterSnapshotId, null,
                        WorkforceRosterSnapshotContent.Kind, rows, digest.Sha256, null, actor, Now));
            return fixture;
        }

        static WorkRelationshipView Job(Uuid tenantId, Uuid personId, string workerId) =>
            new(tenantId, WorkRelationship.IdFor(tenantId, workerId), 1, personId, workerId,
                "employee", "active", new DateOnly(2025, 1, 6), null, "Engineering", null, null,
                false, "manual", ActorReference.ForMember(Uuid.CreateVersion4(), "Admin"), Now);

        static Result Command(CommandFailure? failure) => failure is null
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict, failure.Message!));

        /// <summary>Dispatches the personal request; a successful admission is applied to its participant at once.</summary>
        public async Task<Result<OperationAcceptedResponse>> AcknowledgeHttpAsync(AcknowledgePolicy request,
            Uuid userId, RequestErrorKind? expectedFailure = null)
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
            var applied = await CampaignSeed.ApplyAdmittedAsync(Provider, TenantId, request.CampaignId,
                request.PersonId, result.Value.OperationId, CampaignParticipantResultKind.PolicyAcknowledgement);
            Assert.True(applied.IsSuccess, applied.Error?.Message);
            return result;
        }

        public async Task<PolicyAcknowledgementRecorded> AppliedAcknowledgementAsync(Uuid campaignId, Uuid personId) =>
            (await CampaignSeed.ParticipantAsync(Provider, TenantId, campaignId, personId)).Acknowledgement!;

        public RequestScenario Scenario(Uuid userId) => RequestScenario.For(Provider)
            .GivenActor(ProgramManagementServices.Actor(userId));

        public async Task ProjectCampaignsAsync()
        {
            var events = Provider.GetRequiredService<IDomainEventReader>();
            var directory = (FitzCampaignDirectory)Provider.GetRequiredService<ICampaignDirectoryReader>();
            var pattern = EventStreamPattern.ForPattern(TenantId.ToString(), "policy-distribution-campaigns");
            var checkpoint = await directory.LoadCheckpointAsync(TenantId);
            await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
                new CheckpointIdentity(FitzCampaignDirectory.ProjectorName, pattern), checkpoint));
            var cursor = checkpoint.Cursor;
            await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
            {
                await directory.ApplyAsync(record.Event);
                cursor = record.NextCursor;
            }
            await batch.CommitAsync(new ProjectionCheckpoint(cursor));
        }

        public async Task<PolicyVersionView> ApprovePolicyAsync()
        {
            var registration = await Scenario(AuthorUserId).When(new CreatePolicyDraft(Policy.IdFor(TenantId, ProgramId, "POL-AC"), TenantId,
                ProgramId, "POL-AC", new PolicyContent("Access Control Policy", "Govern access",
                    PolicyAudience.CoreSecurity, null, 12, "All access is reviewed.", null,
                    "Security lead", []))).ExpectSuccess();
            var review = await PersonalPolicyDecisionTransportTests.SendHttpAsync(Provider, ReviewerUserId, new ReviewPolicyDraft(Uuid.CreateVersion4(), TenantId,
                ProgramId, registration.Value.PolicyId, 1, "accept", "Accurate"));
            await PersonalPolicyDecisionTransportTests.SendHttpAsync(Provider, AuthorUserId, new ApprovePolicy(Uuid.CreateVersion4(), TenantId, ProgramId,
                    registration.Value.PolicyId, 1, review.Value.DecisionId,
                    new DateOnly(2026, 10, 1), true, "Self approval"), RequestErrorKind.Forbidden);
            var approved = await PersonalPolicyDecisionTransportTests.SendHttpAsync(Provider, ManagerUserId, new ApprovePolicy(Uuid.CreateVersion4(), TenantId,
                ProgramId, registration.Value.PolicyId, 1, review.Value.DecisionId,
                new DateOnly(2026, 10, 1), true, "Approved"));
            return approved.Value;
        }

        public async Task<CampaignRegistration> LaunchAsync(PolicyVersionView version)
        {
            var launched = await Scenario(ManagerUserId).When(new LaunchPolicyCampaign(Uuid.CreateVersion4(), TenantId,
                ProgramId, version.PolicyId, version.Version, RosterSnapshotId,
                DateOnly.FromDateTime(Now.UtcDateTime).AddDays(30))).ExpectSuccess();
            return launched.Value;
        }

        public AcknowledgePolicy Acknowledge(Uuid campaignId, Uuid personId,
            PolicyVersionView version, long expectedRevision = 1) => new(Uuid.CreateVersion4(), TenantId, ProgramId,
            campaignId, personId, version.Version, version.ContentSha256,
            PolicyDistributionCampaign.DefaultAcknowledgementText, expectedRevision);
    }

    sealed class ManagerPermissions(IReadOnlySet<Uuid> managers) : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            string permission, CancellationToken ct = default) => ValueTask.FromResult(
            permission == IProgramReadRequest.ReadPermission || managers.Contains(userId));
    }
}

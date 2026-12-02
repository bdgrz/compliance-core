using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Contracts;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Operations.Services;
using Bdgrz.Compliance.Features.Policies.Contracts;
using Bdgrz.Compliance.Features.Policies.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.UserIdentities.Models;
using Bdgrz.Compliance.Features.Work.Models;
using Bdgrz.Compliance.Features.Work.Readers;
using Bdgrz.Compliance.Features.Work.Rules;
using Bdgrz.Compliance.Features.Work.Services;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.AuditorRequests.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Criteria.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NamedRecords.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Processes.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.Snapshots.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Workforce.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.ControlMappings.Readers;
using Bdgrz.Compliance.Features.Controls.Readers;
using Bdgrz.Compliance.Features.Evaluations.Readers;
using Bdgrz.Compliance.Features.Evidence.Readers;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Operations.Readers;
using Bdgrz.Compliance.Features.Policies.Aggregates;
using Bdgrz.Compliance.Features.Policies.Models;
using Bdgrz.Compliance.Features.Policies.Readers;
using Bdgrz.Compliance.Features.Providers.Aggregates;
using Bdgrz.Compliance.Features.Risks.Readers;
using Bdgrz.Compliance.Features.SourceFacts.Readers;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Authorizers;
using Bdgrz.Compliance.Features.Work.Commands;
using Bdgrz.Compliance.Features.Work.Projections;
namespace Bdgrz.Compliance.Tests.Features.Work.Tests;

public sealed class FitzPolicyDecisionWorkItemDirectoryTests
{
    [Fact]
    public async Task ShouldPreserveCurrentSourceAuthorityGivenCurrentPolicyHolder()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var client = new InMemoryKvClient();
        var state = StoredPolicy(tenantId, programId, new OperatingHolder(OperatingAuthority.ProgramManagerHolder, programId));
        await StoreAsync(client, state);
        var fixture = await OperationsFixture.CreateAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(client,
            scope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);

        // Act
        var work = await directory.LoadProgramAsync(tenantId, programId, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(work.IsSuccess);
        var candidate = Assert.Single(work.Value);
        Assert.Equal(new OperatingHolder(OperatingAuthority.ProgramManagerHolder, programId), candidate.Responsible);
        Assert.Equal(Assert.Single(state.Items).WorkItemId, candidate.WorkItemId);
        Assert.Equal(Assert.Single(state.Items).Excluded, candidate.Excluded);
    }

    [Theory]
    [InlineData("program_reviewer", false)]
    [InlineData("program_reviewer", true)]
    [InlineData("program_manager", true)]
    [InlineData("member", false)]
    [InlineData("program_recorder", false)]
    public async Task ShouldRejectPolicyProjectionGivenWrongProgramOrUnknownHolder(string kind, bool wrongProgram)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var client = new InMemoryKvClient();
        await StoreAsync(client, StoredPolicy(tenantId, programId,
            new OperatingHolder(kind, wrongProgram ? Uuid.CreateVersion4() : programId)));
        var fixture = await OperationsFixture.CreateAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(client,
            scope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);

        // Act
        var work = await directory.LoadProgramAsync(tenantId, programId, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.False(work.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, work.Error.Kind);
    }

    static PolicyDecisionWorkState StoredPolicy(Uuid tenantId, Uuid programId, OperatingHolder holder)
    {
        var policyId = Policy.IdFor(tenantId, programId, "POL-WORK");
        return new PolicyDecisionWorkState(tenantId, programId, policyId, 1,
            [new AccountableWorkItemView(tenantId, programId, Uuid.CreateVersion4(),
                "policy_draft_review", policyId, null, null, "Review policy", "Pending review",
                null, null, "review", $"/api/v1/tenants/{tenantId}/programs/{programId}/policies/{policyId}/reviews",
                holder, null, [Uuid.CreateVersion4()], DateTimeOffset.UtcNow)]);
    }

    static async Task StoreAsync(InMemoryKvClient client, PolicyDecisionWorkState state)
    {
        var route = await new PolicyRouteReader(client).GetRouteAsync(state.TenantId);
        await using var tx = await client.BeginAsync(route, KvMode.ReadWrite);
        await PolicyDecisionWorkItemDirectorySchema.Policies.InsertAsync(tx, state);
        await tx.CommitAsync(KvDurability.Sync);
    }

    sealed class PolicyRouteReader(IKvClient client)
        : FitzKvProjectionStore(client, "kv://bdgrz/accountable-work-items/policy-decisions-v3",
            FitzPolicyDecisionWorkItemDirectory.ProjectorName)
    {
        public async Task<string> GetRouteAsync(Uuid tenantId)
        {
            await using var tx = await BeginReadAsync(tenantId.ToString());
            return tx.Route;
        }
    }

    [Fact]
    public async Task ShouldPreserveOldGenerationAndFailClosedUntilReplayGivenCurrentV1Checkpoint()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, 12);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        var client = new InMemoryKvClient();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var policy = await services.GetRequiredService<PolicyReader>().ReadAsync(fixture.TenantId, fixture.ProgramId, policyId);
        var sourceCandidate = Assert.Single(PolicyDecisionWork.Candidates(policy, policy.ToView(fixture.Today)!,
            fixture.TenantId, fixture.ProgramId, DateOnly.MaxValue, null));
        var legacyState = new PolicyDecisionWorkState(fixture.TenantId, fixture.ProgramId, policyId,
            policy.Revision, [AccountableWorkItemView.FromCandidate(fixture.TenantId, fixture.ProgramId,
                sourceCandidate with { Responsible = new OperatingHolder(OperatingAuthority.ProgramReviewerHolder,
                    fixture.ProgramId) })]);
        var legacy = new LegacyPolicyStore(client);
        var sourceCheckpoint = await ReadPolicyCheckpointAsync(events, fixture.TenantId);
        await legacy.SeedAsync(legacyState, sourceCheckpoint);
        var directory = new FitzPolicyDecisionWorkItemDirectory(client, services.GetRequiredService<PolicyReader>(), TimeProvider.System);
        var authority = services.GetRequiredService<OperatingAuthority>();
        var actor = new OperationsActor(fixture.ApproverUserId, fixture.ApproverMemberId, "Approver");
        WorkQueueReader Queue(FitzPolicyDecisionWorkItemDirectory source) => new(reader, services.GetRequiredService<WorkAssignmentReader>(), services.GetRequiredService<Bdgrz.Compliance.Features.Controls.Readers.ControlReader>(), services.GetRequiredService<PolicyReader>(), authority, TimeProvider.System,
            new WorkQueueReadConsistency(events, [source]), accountableWorkItems: [source],
            operatingReader: services.GetRequiredService<ControlOperationsReader>(),
            mappingReader: services.GetRequiredService<ControlMappingReader>(),
            applicabilityReader: services.GetRequiredService<ApplicabilityReader>(),
            evaluationReader: services.GetRequiredService<ControlEvaluationReader>(),
            riskGovernance: services.GetRequiredService<Bdgrz.Compliance.Features.Risks.Readers.RiskGovernanceReader>(),
            evidenceRequests: services.GetRequiredService<Bdgrz.Compliance.Features.Evidence.Readers.EvidenceRequestReader>());

        // Act
        var before = await Queue(directory).ReadAsync(fixture.TenantId, fixture.ProgramId, actor, 30,
            CancellationToken.None);

        // Assert
        Assert.False(before.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, before.Error.Kind);
        Assert.True(before.Error.IsTransient);
        Assert.Equal(ProjectionCheckpoint.Start, await directory.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken));
        Assert.Equal(0, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));

        // Act: rebuild only the new generation from retained source events.
        var identity = new CheckpointIdentity(FitzPolicyDecisionWorkItemDirectory.ProjectorName,
            directory.SourcePattern(fixture.TenantId));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await foreach (var record in events.ReadAsync(directory.SourcePattern(fixture.TenantId), EventCursor.Start, CancellationToken.None))
                await directory.ApplyAsync(record.Event);
            await batch.CommitAsync(sourceCheckpoint, TestContext.Current.CancellationToken);
        }
        var restarted = new FitzPolicyDecisionWorkItemDirectory(client, services.GetRequiredService<PolicyReader>(), TimeProvider.System);
        var after = await Queue(restarted).ReadAsync(fixture.TenantId, fixture.ProgramId, actor, 30,
            CancellationToken.None);
        var oldState = await legacy.ReadAsync(fixture.TenantId, policyId);

        // Assert
        Assert.True(after.IsSuccess);
        var item = Assert.Single(after.Value.Entries).Item;
        Assert.Equal(sourceCandidate.WorkItemId, item.WorkItemId);
        Assert.Equal(OperatingAuthority.ProgramManagerHolder, item.Responsible.Kind);
        Assert.Equal(sourceCheckpoint, await restarted.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken));
        Assert.Equal(1, await restarted.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
        Assert.Equivalent(legacyState, oldState.State, strict: true);
        Assert.Equal(17, oldState.Revision);
        Assert.Equal(sourceCheckpoint, await legacy.LoadCheckpointAsync(new CheckpointIdentity(
            LegacyPolicyStore.Name, directory.SourcePattern(fixture.TenantId)), TestContext.Current.CancellationToken));
    }

    sealed class LegacyPolicyStore(InMemoryKvClient client)
        : FitzKvProjectionStore(client, "kv://bdgrz/accountable-work-items/policy-decisions-v1", Name)
    {
        public const string Name = "AccountableWorkItemPolicyDecisionV1";

        public async Task SeedAsync(PolicyDecisionWorkState state, ProjectionCheckpoint checkpoint)
        {
            var identity = new CheckpointIdentity(Name, EventStreamPattern.ForPattern(state.TenantId.ToString(), "policies"));
            await using var batch = await BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
            await PolicyDecisionWorkItemDirectorySchema.Policies.InsertAsync(Transaction, state);
            await PolicyDecisionWorkItemDirectorySchema.Revisions.InsertAsync(Transaction, new(Name, 17));
            await batch.CommitAsync(checkpoint);
        }

        public async Task<(PolicyDecisionWorkState? State, long? Revision)> ReadAsync(Uuid tenantId, Uuid policyId)
        {
            await using var tx = await BeginReadAsync(tenantId.ToString());
            var state = await PolicyDecisionWorkItemDirectorySchema.Policies.GetAsync(tx, policyId);
            var revision = await PolicyDecisionWorkItemDirectorySchema.Revisions.GetAsync(tx, Name);
            return (state, revision?.Revision);
        }
    }

    [Fact]
    public async Task ShouldProjectPendingReviewWithCurrentSourceCandidateGivenPolicyDraftCreated()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, 12);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);
        var createdAt = At(fixture.Today);
        var created = new PolicyDraftCreatedContent(fixture.TenantId, fixture.ProgramId, policyId,
            Uuid.CreateVersion4(), "POL-WORK", Content(12), "content-hash",
            Actor(fixture.LeadMemberId), fixture.LeadMemberId, createdAt);

        // Act
        await ProjectAsync(directory, events, fixture.TenantId, created);
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken);
        var policy = await sourceScope.ServiceProvider.GetRequiredService<PolicyReader>().ReadAsync(
            fixture.TenantId, fixture.ProgramId, policyId);
        var expected = PolicyDecisionWork.Candidates(policy, policy.ToView(fixture.Today)!,
            fixture.TenantId, fixture.ProgramId, DateOnly.MaxValue, null);

        // Assert
        Assert.True(work.IsSuccess);
        var item = Assert.Single(work.Value);
        var expectedItem = Assert.Single(expected);
        Assert.Equal(expectedItem.WorkItemId, item.WorkItemId);
        Assert.Equal("policy_draft_review", item.Kind);
        Assert.Equal(expectedItem.ActionPath, item.ActionPath);
        Assert.Equal(fixture.LeadMemberId, Assert.Single(item.Excluded));
        Assert.Equal(1, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
        Assert.Equal(await ReadPolicyCheckpointAsync(events, fixture.TenantId),
            await directory.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken));
        Assert.Empty((await directory.LoadProgramAsync(fixture.TenantId, Uuid.CreateVersion4(),
            fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken)).Value);
        Assert.Empty((await directory.LoadProgramAsync(Uuid.CreateVersion4(), fixture.ProgramId,
            fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task ShouldAdvanceFromReviewToApprovalAndKeepNextCycleBeyondHorizonGivenPolicyDecisions()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, 1);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyDraftCreatedContent(fixture.TenantId, fixture.ProgramId, policyId,
                Uuid.CreateVersion4(), "POL-WORK", Content(1), "content-hash",
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, At(fixture.Today)));

        var reviewId = Uuid.CreateVersion4();
        var reviewAt = At(fixture.Today).AddMinutes(1);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.Review(fixture.ProgramId, 1, reviewId, "accept",
                "The policy draft is ready.", Actor(fixture.ReviewerMemberId),
                fixture.ReviewerMemberId, reviewAt));
            return Result.Success;
        });

        // Act
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyReviewedContent(fixture.TenantId, fixture.ProgramId, policyId, 1, reviewId,
                "accept", "The policy draft is ready.", Actor(fixture.ReviewerMemberId),
                fixture.ReviewerMemberId, reviewAt, null));
        var approval = Assert.Single((await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken)).Value);
        var approvalId = Uuid.CreateVersion4();
        var approvedOn = fixture.Today.AddMonths(-1);
        var approvedAt = At(approvedOn).AddMinutes(2);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.Approve(fixture.ProgramId, 1, approvalId, reviewId,
                approvedOn, true, "Approve the policy.", null,
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId, approvedAt));
            return Result.Success;
        });
        var approved = new PolicyApprovedContent(fixture.TenantId, fixture.ProgramId, policyId, 1, 1,
            true, approvalId, reviewId, "content-hash", approvedOn, null, null,
            "Approve the policy.", Actor(fixture.ApproverMemberId), fixture.ApproverMemberId,
            approvedAt, null);

        // Assert
        Assert.Equal("policy_draft_approval", approval.Kind);
        await ProjectAsync(directory, events, fixture.TenantId, approved);
        var dueOn = approvedOn.AddMonths(1);
        var beforeHorizon = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, dueOn.AddDays(-1), null, ct: TestContext.Current.CancellationToken);
        var withinHorizon = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, dueOn, null, ct: TestContext.Current.CancellationToken);
        var periodic = Assert.Single(withinHorizon.Value);
        Assert.True(beforeHorizon.IsSuccess);
        Assert.Empty(beforeHorizon.Value);
        Assert.Equal("policy_periodic_review", periodic.Kind);
        Assert.Equal(dueOn, periodic.DueOn);
        Assert.NotEqual(approval.WorkItemId, periodic.WorkItemId);
        Assert.Equal(3, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));

        var periodicReviewId = Uuid.CreateVersion4();
        var periodicReviewedAt = At(dueOn);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.ConfirmPeriodicReview(fixture.ProgramId, 1, periodicReviewId,
                "The current version remains appropriate.", Actor(fixture.ApproverMemberId),
                fixture.ApproverMemberId, periodicReviewedAt));
            return Result.Success;
        });
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyPeriodicReviewConfirmedContent(fixture.TenantId, fixture.ProgramId, policyId, 1,
                periodicReviewId, dueOn, "The current version remains appropriate.",
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId, periodicReviewedAt));
        var nextDueOn = dueOn.AddMonths(1);
        var oldCycle = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, dueOn, null, ct: TestContext.Current.CancellationToken);
        var nextCycle = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, nextDueOn, null, ct: TestContext.Current.CancellationToken);
        Assert.True(oldCycle.IsSuccess);
        Assert.Empty(oldCycle.Value);
        var next = Assert.Single(nextCycle.Value);
        Assert.Equal(nextDueOn, next.DueOn);
        Assert.NotEqual(periodic.WorkItemId, next.WorkItemId);
        Assert.Equal(4, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldProjectRetirementReviewAndApprovalThenRemoveWorkGivenRetirementLifecycle()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, 12);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyDraftCreatedContent(fixture.TenantId, fixture.ProgramId, policyId,
                Uuid.CreateVersion4(), "POL-WORK", Content(12), "content-hash",
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, At(fixture.Today)));

        var reviewId = Uuid.CreateVersion4();
        var approvalId = Uuid.CreateVersion4();
        var approvedOn = fixture.Today.AddDays(-40);
        var approvedAt = At(approvedOn).AddMinutes(2);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.Review(fixture.ProgramId, 1, reviewId, "accept",
                "The policy draft is ready.", Actor(fixture.ReviewerMemberId),
                fixture.ReviewerMemberId, At(approvedOn).AddMinutes(1)));
            Assert.Null(policy.Approve(fixture.ProgramId, 1, approvalId, reviewId,
                approvedOn, true, "Approve the policy.", null,
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId, approvedAt));
            return Result.Success;
        });
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyApprovedContent(fixture.TenantId, fixture.ProgramId, policyId, 1, 1, true,
                approvalId, reviewId, "content-hash", approvedOn, null, null,
                "Approve the policy.", Actor(fixture.ApproverMemberId),
                fixture.ApproverMemberId, approvedAt, null));

        var retirementReviewId = Uuid.CreateVersion4();
        var proposedAt = At(fixture.Today);
        var effectiveUntil = fixture.Today.AddMonths(12);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.ProposeRetirement(fixture.ProgramId, 1, effectiveUntil,
                "The policy is replaced.", Actor(fixture.LeadMemberId), fixture.LeadMemberId,
                proposedAt));
            return Result.Success;
        });

        // Act
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyRetirementProposedContent(fixture.TenantId, fixture.ProgramId, policyId, 2, 1,
                effectiveUntil, "The policy is replaced.", Actor(fixture.LeadMemberId),
                fixture.LeadMemberId, proposedAt));
        var retirementReview = Assert.Single((await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken)).Value);
        var retirementReviewedAt = At(fixture.Today).AddMinutes(1);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.Review(fixture.ProgramId, 2, retirementReviewId, "accept",
                "Retirement is appropriate.", Actor(fixture.ReviewerMemberId),
                fixture.ReviewerMemberId, retirementReviewedAt));
            return Result.Success;
        });
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyReviewedContent(fixture.TenantId, fixture.ProgramId, policyId, 2,
                retirementReviewId, "accept", "Retirement is appropriate.",
                Actor(fixture.ReviewerMemberId), fixture.ReviewerMemberId,
                retirementReviewedAt, null));
        var retirementApproval = Assert.Single((await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken)).Value);
        var retirementId = Uuid.CreateVersion4();
        var retiredAt = At(fixture.Today).AddMinutes(2);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.ApproveRetirement(fixture.ProgramId, 2, retirementId,
                retirementReviewId, "The replacement is active.",
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId, retiredAt));
            return Result.Success;
        });
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyRetiredContent(fixture.TenantId, fixture.ProgramId, policyId, 2, 1,
                retirementId, retirementReviewId, effectiveUntil,
                "The replacement is active.", Actor(fixture.ApproverMemberId),
                fixture.ApproverMemberId, retiredAt, null));
        var retired = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("policy_retirement_review", retirementReview.Kind);
        Assert.Equal("policy_retirement_approval", retirementApproval.Kind);
        Assert.NotEqual(retirementReview.WorkItemId, retirementApproval.WorkItemId);
        Assert.True(retired.IsSuccess);
        Assert.Empty(retired.Value);
        Assert.Equal(5, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldReopenReturnedDraftWithNewIdentityGivenRequestedChangesThenRevision()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, 12);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyDraftCreatedContent(fixture.TenantId, fixture.ProgramId, policyId,
                Uuid.CreateVersion4(), "POL-WORK", Content(12), "content-hash",
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, At(fixture.Today)));
        var original = Assert.Single((await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken)).Value);

        var reviewId = Uuid.CreateVersion4();
        var reviewedAt = At(fixture.Today).AddMinutes(1);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.Review(fixture.ProgramId, 1, reviewId, "request_changes",
                "Clarify the owner responsibilities.", Actor(fixture.ReviewerMemberId),
                fixture.ReviewerMemberId, reviewedAt));
            return Result.Success;
        });
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyReviewedContent(fixture.TenantId, fixture.ProgramId, policyId, 1, reviewId,
                "request_changes", "Clarify the owner responsibilities.",
                Actor(fixture.ReviewerMemberId), fixture.ReviewerMemberId, reviewedAt, null));
        var returned = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken);

        var revisedAt = At(fixture.Today).AddMinutes(2);
        var revisedContent = Content(12, "Revised Access Control Policy");
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.Revise(fixture.ProgramId, 1, revisedContent,
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, revisedAt));
            return Result.Success;
        });

        // Act
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyDraftRevisedContent(fixture.TenantId, fixture.ProgramId, policyId, 2,
                revisedContent, "revised-content-hash", null,
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, revisedAt));
        var revised = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(returned.IsSuccess);
        Assert.Empty(returned.Value);
        Assert.True(revised.IsSuccess);
        var reopened = Assert.Single(revised.Value);
        Assert.Equal("policy_draft_review", reopened.Kind);
        Assert.Contains("revision 2", reopened.Reason, StringComparison.Ordinal);
        Assert.NotEqual(original.WorkItemId, reopened.WorkItemId);
    }

    [Fact]
    public async Task ShouldKeepDuePeriodicReviewBesideSuccessorDraftGivenCurrentApprovedVersion()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, 1);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyDraftCreatedContent(fixture.TenantId, fixture.ProgramId, policyId,
                Uuid.CreateVersion4(), "POL-WORK", Content(1), "content-hash",
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, At(fixture.Today)));

        var reviewId = Uuid.CreateVersion4();
        var approvalId = Uuid.CreateVersion4();
        var approvedOn = fixture.Today.AddMonths(-2);
        var approvedAt = At(approvedOn).AddMinutes(2);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.Review(fixture.ProgramId, 1, reviewId, "accept",
                "The policy draft is ready.", Actor(fixture.ReviewerMemberId),
                fixture.ReviewerMemberId, At(approvedOn).AddMinutes(1)));
            Assert.Null(policy.Approve(fixture.ProgramId, 1, approvalId, reviewId,
                approvedOn, true, "Approve the policy.", null,
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId, approvedAt));
            return Result.Success;
        });
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyApprovedContent(fixture.TenantId, fixture.ProgramId, policyId, 1, 1, true,
                approvalId, reviewId, "content-hash", approvedOn, null, null,
                "Approve the policy.", Actor(fixture.ApproverMemberId),
                fixture.ApproverMemberId, approvedAt, null));
        var revisedAt = At(fixture.Today);
        var revisedContent = Content(1, "Successor Access Control Policy");
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.ProposeSuccessor(fixture.ProgramId, 1, revisedContent,
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, revisedAt));
            return Result.Success;
        });

        // Act
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyDraftRevisedContent(fixture.TenantId, fixture.ProgramId, policyId, 2,
                revisedContent, "successor-content-hash", 1,
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, revisedAt));
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(work.IsSuccess);
        Assert.Collection(work.Value.OrderBy(static item => item.Kind, StringComparer.Ordinal),
            item => Assert.Equal("policy_draft_review", item.Kind),
            item => Assert.Equal("policy_periodic_review", item.Kind));
        Assert.Equal(2, work.Value.Select(static item => item.WorkItemId).Distinct().Count());
    }

    [Fact]
    public async Task ShouldRemovePendingWorkAfterDraftDiscardGivenCurrentProjection()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, 12);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyDraftCreatedContent(fixture.TenantId, fixture.ProgramId, policyId,
                Uuid.CreateVersion4(), "POL-WORK", Content(12), "content-hash",
                Actor(fixture.LeadMemberId), fixture.LeadMemberId, At(fixture.Today)));
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.Null(policy.Discard(fixture.ProgramId, 1, "No longer required.",
                Actor(fixture.LeadMemberId), At(fixture.Today).AddMinutes(1)));
            return Result.Success;
        });

        // Act
        await ProjectAsync(directory, events, fixture.TenantId,
            new PolicyDraftDiscardedContent(fixture.TenantId, fixture.ProgramId, policyId, 1,
                "No longer required.", Actor(fixture.LeadMemberId), At(fixture.Today).AddMinutes(1)));
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            fixture.Today, fixture.Today.AddDays(30), null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(work.IsSuccess);
        Assert.Empty(work.Value);
        Assert.Equal(2, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRejectLaggingPolicyWorkProjectionGivenPendingPolicyEvent()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await SeedDraftAsync(fixture, Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK"), 12);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<PolicyReader>(), TimeProvider.System);
        var consistency = new WorkQueueReadConsistency(events, [directory]);

        // Act
        var captured = await consistency.CaptureAsync(fixture.TenantId, CancellationToken.None);

        // Assert
        Assert.False(captured.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, captured.Error.Kind);
        Assert.True(captured.Error.IsTransient);
    }

    static async Task SeedDraftAsync(OperationsFixture fixture, Uuid policyId, int cadenceMonths)
    {
        await ProgramManagementServices.SeedAsync(fixture.Provider, new PolicyRules(fixture.TenantId,
            policyId), policy =>
        {
            Assert.True(policy.Create(fixture.ProgramId, Uuid.CreateVersion4(), "POL-WORK",
                Content(cadenceMonths), Actor(fixture.LeadMemberId), fixture.LeadMemberId,
                At(fixture.Today)).IsSuccess);
            return Result.Success;
        });
    }

    static async Task ProjectAsync(FitzPolicyDecisionWorkItemDirectory directory,
        IDomainEventReader events, Uuid tenantId, IPolicyMutationContent domainEvent)
    {
        var identity = new CheckpointIdentity(FitzPolicyDecisionWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "policies"));
        var current = await directory.LoadCheckpointAsync(tenantId);
        var source = await ReadPolicyCheckpointAsync(events, tenantId);
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            current));
        await directory.ApplyAsync(await new PolicyProjectionFacts().FreezeAsync(domainEvent));
        await batch.CommitAsync(source);
    }

    static async Task<ProjectionCheckpoint> ReadPolicyCheckpointAsync(IDomainEventReader events,
        Uuid tenantId)
    {
        var cursor = EventCursor.Start;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(
                           tenantId.ToString(), "policies"), cursor, CancellationToken.None))
            cursor = record.NextCursor;
        return new ProjectionCheckpoint(cursor);
    }

    static PolicyContent Content(int cadenceMonths, string title = "Access Control Policy") => new(title,
        "Govern access", PolicyAudience.CoreSecurity, null, cadenceMonths, "Policy body", null,
        "Security owner", []);

    static ActorReference Actor(Uuid memberId) => ActorReference.ForMember(memberId,
        memberId.ToString());

    static DateTimeOffset At(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}

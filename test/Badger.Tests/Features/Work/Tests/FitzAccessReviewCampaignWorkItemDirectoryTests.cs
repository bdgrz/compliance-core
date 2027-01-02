using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Work.Tests;

public sealed class FitzAccessReviewCampaignWorkItemDirectoryTests
{
    [Fact]
    public async Task ShouldProjectReviewAndRemediationAsSeparateStableWorkGivenSourceChanges()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var launched = await fixture.LaunchAsync(populationId);
        var campaign = await fixture.CampaignAsync(launched.CampaignId);
        var itemId = ItemId(campaign, "ada", "deploy");
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = CreateDirectory(sourceScope.ServiceProvider);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();

        // Act
        await ProjectAsync(directory, events, fixture.TenantId);
        var initialProjectionRevision = await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken);
        await ProjectAsync(directory, events, fixture.TenantId);
        Assert.Equal(initialProjectionRevision, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
        var repeatedLaunchProjection = await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var review = Assert.Single(repeatedLaunchProjection.Value,
            candidate => candidate.SourceId == itemId);
        var selfReviewItemId = ItemId(campaign, "rae", "admin");
        var selfReview = Assert.Single(repeatedLaunchProjection.Value, candidate =>
            candidate.SourceId == selfReviewItemId && candidate.Kind == WorkSource.AccessReviewReview);
        await fixture.SendAsync(fixture.ReviewerUserId, fixture.Decision(launched.CampaignId, itemId, 1, "revoke",
            "No longer required."));
        await ProjectAsync(directory, events, fixture.TenantId);
        var afterDecision = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var remediation = Assert.Single(afterDecision.Value,
            candidate => candidate.SourceId == itemId);
        await fixture.SendAsync(fixture.ManagerUserId,
            fixture.Change(launched.CampaignId, itemId, 2, "ticket-42", "Disable the stale grant."));
        await ProjectAsync(directory, events, fixture.TenantId);
        var afterProviderChange = await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var providerChanged = Assert.Single(afterProviderChange.Value,
            candidate => candidate.SourceId == itemId);
        var revisionAfterProviderChange = await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken);
        await ProjectAsync(directory, events, fixture.TenantId);
        var replayed = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var otherProgram = await directory.LoadProgramAsync(fixture.TenantId,
            Uuid.CreateVersion4(), DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var otherTenant = await directory.LoadProgramAsync(Uuid.CreateVersion4(),
            fixture.ProgramId, DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(WorkSource.AccessReviewReview, review.Kind);
        Assert.Equal("record_decision", review.NextAction);
        Assert.Equal(fixture.ReviewerMemberId, review.Responsible.Id);
        Assert.Equal(fixture.ProgramId, review.ProgramId);
        Assert.Equal(fixture.InstanceId, review.RestrictedSystemInstanceId);
        Assert.True(selfReview.RequiresSeparationOfDutiesWaiver);
        Assert.Contains(fixture.ReviewerMemberId, selfReview.Excluded);
        Assert.Equal(WorkSource.AccessReviewRemediation, remediation.Kind);
        Assert.Equal("record_remediation_change", remediation.NextAction);
        Assert.Equal(fixture.RemediationOwnerMemberId, remediation.Responsible.Id);
        Assert.NotEqual(review.WorkItemId, remediation.WorkItemId);
        Assert.Equal(remediation.WorkItemId, providerChanged.WorkItemId);
        Assert.Contains("verification", providerChanged.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("verify_remediation", providerChanged.NextAction);
        Assert.EndsWith("/remediation-verifications", providerChanged.ActionPath,
            StringComparison.Ordinal);
        Assert.Equal(revisionAfterProviderChange, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
        Assert.Single(replayed.Value, candidate => candidate.WorkItemId == remediation.WorkItemId);
        Assert.Empty(otherProgram.Value);
        Assert.Empty(otherTenant.Value);
    }

    [Fact]
    public async Task ShouldExcludeEveryLinkedMemberFromOwnReviewGivenSubjectWithSeveralLinks()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        await PersonLinkProcess.LinkAsync(fixture.Provider, fixture.TenantId, fixture.ReviewerPersonId,
            fixture.ApproverUserId, TestContext.Current.CancellationToken);
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var launched = await fixture.LaunchAsync(populationId);
        var itemId = ItemId(await fixture.CampaignAsync(launched.CampaignId), "rae", "admin");
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = CreateDirectory(sourceScope.ServiceProvider);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await ProjectAsync(directory, events, fixture.TenantId);
        var revision = await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken);

        // Act
        await ProjectAsync(directory, events, fixture.TenantId);
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, DateTimeOffset.UtcNow,
            DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        var review = Assert.Single(work.Value, candidate => candidate.SourceId == itemId);
        Assert.Contains(fixture.ReviewerMemberId, review.Excluded);
        Assert.Contains(fixture.ApproverMemberId, review.Excluded);
        Assert.Equal(revision, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRestoreRemediationWorkGivenExceptionExpiresWithoutNewEvent()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var launched = await fixture.LaunchAsync(populationId);
        var campaign = await fixture.CampaignAsync(launched.CampaignId);
        var itemId = ItemId(campaign, "ada", "deploy");
        var decision = await fixture.SendAsync(fixture.ReviewerUserId,
            fixture.Decision(launched.CampaignId, itemId, 1, "revoke", "No longer required."));
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(1);
        await fixture.SendAsync(fixture.ManagerUserId,
            fixture.Exception(launched.CampaignId, itemId, 2, "Short-lived exception while access is disabled.",
                expiresAt));
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = CreateDirectory(sourceScope.ServiceProvider);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();

        // Act
        await ProjectAsync(directory, events, fixture.TenantId);
        var covered = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            expiresAt.AddTicks(-1), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var expired = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            expiresAt, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("revoke", decision.Decision);
        Assert.DoesNotContain(covered.Value, candidate => candidate.SourceId == itemId);
        Assert.Equal(WorkSource.AccessReviewRemediation,
            Assert.Single(expired.Value, candidate => candidate.SourceId == itemId).Kind);
    }

    [Fact]
    public async Task ShouldRemoveRemediationWorkGivenIndependentPopulationVerification()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var launched = await fixture.LaunchAsync(populationId);
        var campaign = await fixture.CampaignAsync(launched.CampaignId);
        var itemId = ItemId(campaign, "ada", "deploy");
        var decision = await fixture.SendAsync(fixture.ReviewerUserId,
            fixture.Decision(launched.CampaignId, itemId, 1, "revoke", "No longer required."));
        var currentFacts = AccessReviewFixture.StandardFacts();
        var laterFacts = new AccessPopulationFacts(currentFacts.Principals,
            currentFacts.Entitlements,
            currentFacts.GroupMembers.Where(static membership =>
                membership.GroupProviderSubjectId != "deployer" ||
                membership.MemberProviderSubjectId != "ada").ToArray(),
            currentFacts.Assignments);
        await Task.Delay(20, TestContext.Current.CancellationToken);
        var (laterPopulationId, _) = await fixture.AcceptAsync(laterFacts,
            DateTimeOffset.UtcNow);
        var verification = await fixture.SendAsync(fixture.ManagerUserId,
            fixture.Verification(launched.CampaignId, itemId, 2, laterPopulationId));
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = CreateDirectory(sourceScope.ServiceProvider);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();

        // Act
        await ProjectAsync(directory, events, fixture.TenantId);
        var candidates = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("removed", verification.Outcome);
        Assert.DoesNotContain(candidates.Value, candidate => candidate.SourceId == itemId);
    }

    [Fact]
    public async Task ShouldReassignCurrentReviewerWithoutChangingWorkIdentityGivenEligibilityLoss()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var launched = await fixture.LaunchAsync(populationId, fixture.ApproverMemberId,
            "Reviewer delegation.");
        var campaign = await fixture.CampaignAsync(launched.CampaignId);
        var itemId = ItemId(campaign, "ada", "deploy");
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = CreateDirectory(sourceScope.ServiceProvider);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await ProjectAsync(directory, events, fixture.TenantId);
        var before = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var beforeCandidate = Assert.Single(before.Value, candidate => candidate.SourceId == itemId);
        var revisionBefore = await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken);
        fixture.Permissions.Deny(fixture.ApproverUserId,
            Badger.Features.Programs.Contracts.IProgramReadRequest.ReadPermission);
        await fixture.SendAsync(fixture.ManagerUserId, new ReassignAccessReviewResponsibility(
            Uuid.CreateVersion4(), fixture.TenantId, launched.CampaignId, itemId, AccessReviewResponsibilityKind.Reviewer,
            1, fixture.ReviewerMemberId, "Original reviewer lost Program queue access.",
            "Appointed the access owner as the review delegate."));

        // Act
        await ProjectAsync(directory, events, fixture.TenantId);
        var after = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var afterCandidate = Assert.Single(after.Value, candidate => candidate.SourceId == itemId);

        // Assert
        Assert.Equal(beforeCandidate.WorkItemId, afterCandidate.WorkItemId);
        Assert.Equal(fixture.ApproverMemberId, beforeCandidate.Responsible.Id);
        Assert.Equal(fixture.ReviewerMemberId, afterCandidate.Responsible.Id);
        Assert.Equal(revisionBefore + 1, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldSeparateCampaignReadVisibilityFromRemediationAuthorityGivenManagerRead()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync(applicationRestricted: true);
        fixture.AllowManagerRestrictedRead();
        fixture.Permissions.Deny(fixture.ManagerUserId,
            Badger.Features.AccessControl.Services.RbacPermissions.AccessReviewManage);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var services = sourceScope.ServiceProvider;
        var eligibility = new AccessReviewQueueEligibility(
            services.GetRequiredService<IAggregateReader>(),
            new ProgramScopedQueueRead(fixture.ProgramId), fixture.Permissions,
            services.GetRequiredService<Badger.Features.Applications.Services.RestrictedApplicationVisibility>());

        // Act
        var canRead = await eligibility.CanReadAsync(fixture.TenantId, fixture.ProgramId,
            fixture.ManagerMemberId, fixture.InstanceId, CancellationToken.None);
        var canReview = await eligibility.CanReviewAsync(fixture.TenantId, fixture.ProgramId,
            fixture.ManagerMemberId, fixture.InstanceId, CancellationToken.None);
        var canRemediate = await eligibility.CanRemediateAsync(fixture.TenantId, fixture.ProgramId,
            fixture.ManagerMemberId, fixture.InstanceId, CancellationToken.None);
        var crossProgramRead = await eligibility.CanReadAsync(fixture.TenantId,
            Uuid.CreateVersion4(), fixture.ManagerMemberId, fixture.InstanceId,
            CancellationToken.None);

        // Assert
        Assert.True(canRead);
        Assert.True(canReview);
        Assert.False(canRemediate);
        Assert.False(crossProgramRead);
    }

    [Fact]
    public async Task ShouldExcludeUnroutedLegacyCampaignGivenTenantDirectLaunch()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var routed = await fixture.LaunchAsync(populationId);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = CreateDirectory(sourceScope.ServiceProvider);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await ProjectAsync(directory, events, fixture.TenantId);
        var routedCandidates = await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var (legacyCampaignId, _) = await fixture.SeedLegacyCampaignAsync(routed.CampaignId);

        // Act
        await ProjectAsync(directory, events, fixture.TenantId);
        var candidates = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            DateTimeOffset.UtcNow, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEqual(routed.CampaignId, legacyCampaignId);
        Assert.Equal(routedCandidates.Value.Select(static candidate => candidate.WorkItemId)
                .Order().ToArray(),
            candidates.Value.Select(static candidate => candidate.WorkItemId).Order().ToArray());
    }

    [Fact]
    public async Task ShouldRejectPartialFrozenRouteWithoutAdvancingCheckpointGivenMalformedCampaign()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var routed = await fixture.LaunchAsync(populationId);
        var source = await fixture.CampaignAsync(routed.CampaignId);
        await AccessReviewCampaignFacts.SeedLaunchedAsync(fixture.Provider, fixture.TenantId, Uuid.CreateVersion4(),
            source.Reviewers, source.Items.Select(static item => item.Item).ToArray(), source.LaunchedBy,
            source.LaunchedAt, fixture.ProgramId, null);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = CreateDirectory(sourceScope.ServiceProvider);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        var before = await directory.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken);

        // Act
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await ProjectAsync(directory, events, fixture.TenantId));
        var after = await directory.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("both its Program and remediation owner", error.Message,
            StringComparison.Ordinal);
        Assert.Equal(before, after);
    }

    sealed class ProgramScopedQueueRead(Uuid permittedProgramId)
        : Badger.Features.AccessControl.Authorizers.IAccessGrantPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            Uuid programId, string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(programId == permittedProgramId &&
                permission == Badger.Features.Programs.Contracts.IProgramReadRequest.ReadPermission);

        public ValueTask<Badger.Features.AccessControl.Readers.ProgramAccessVisibility>
            GetProgramVisibilityAsync(Uuid tenantId, Uuid userId, Uuid memberId,
                string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(new Badger.Features.AccessControl.Readers.ProgramAccessVisibility(
                false, new HashSet<Uuid> { permittedProgramId }));
    }

    static FitzAccessReviewCampaignWorkItemDirectory CreateDirectory(IServiceProvider services) =>
        new(new InMemoryKvClient(), services.GetRequiredService<IAggregateReader>(),
            services.GetRequiredService<Badger.Features.Content.Contracts.IImmutableContentStore>(),
            services.GetRequiredService<IDomainEventReader>());

    static Uuid ItemId(AccessReviewCampaignView campaign, string subject, string entitlement) =>
        Assert.Single(campaign.Items, item => item.Item.ProviderSubjectId == subject &&
            item.Item.ProviderEntitlementId == entitlement).Item.ItemId;

    static async Task ProjectAsync(FitzAccessReviewCampaignWorkItemDirectory directory,
        IDomainEventReader events, Uuid tenantId)
    {
        var pattern = directory.SourcePattern(tenantId);
        var identity = new CheckpointIdentity(
            FitzAccessReviewCampaignWorkItemDirectory.ProjectorName, pattern);
        var current = await directory.LoadCheckpointAsync(tenantId);
        var cursor = current.Cursor;
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            current));
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            await directory.ApplyAsync(record.Event);
            cursor = record.NextCursor;
        }
        await batch.CommitAsync(new ProjectionCheckpoint(cursor));
    }
}

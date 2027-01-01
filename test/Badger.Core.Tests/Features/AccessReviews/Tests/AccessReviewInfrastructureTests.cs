using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Authorizers;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Events;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AccessReviewInfrastructureTests
{
    static readonly ActorReference Actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Actor");

    [Fact]
    public async Task ShouldProjectPopulationStatusIdempotentlyGivenReplayedEvents()
    {
        // Arrange
        var directory = new FitzAccessPopulationDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var populationId = Uuid.CreateVersion4();
        var stream = new EventStreamAddress(tenantId.ToString(), AccessPopulation.Area, populationId.ToString());
        var opened = new AccessPopulationOpened(tenantId, populationId, Uuid.CreateVersion4(),
            instanceId, 1, DateTimeOffset.UtcNow.AddDays(-1), "manual_attestation", "Export", Actor,
            DateTimeOffset.UtcNow, AccessReviewFacts.Provenance(stream, "OpenAccessPopulation", populationId),
            AccessReviewFacts.Response(), AccessReviewFacts.Response());
        var recorded = new AccessPopulationFactsRecorded(tenantId, populationId, 2,
            AccessReviewFacts.Response(), Actor, DateTimeOffset.UtcNow,
            AccessReviewFacts.Provenance(stream, "RecordAccessPopulationFacts"), AccessReviewFacts.Response(),
            AccessReviewFacts.Response());
        var accepted = new AccessPopulationAccepted(tenantId, populationId, 3, Uuid.CreateVersion4(),
            new string('a', 64), Uuid.CreateVersion4(), "Attested.", Actor, DateTimeOffset.UtcNow,
            AccessReviewFacts.Provenance(stream, "AcceptAccessPopulation"), AccessReviewFacts.Response(),
            AccessReviewFacts.Response());

        // Act
        await ProjectAsync(directory, tenantId, opened, recorded, accepted, opened, recorded, accepted);
        var page = await directory.ListAsync(tenantId, instanceId, 10, null, TestContext.Current.CancellationToken);
        var otherTenant = await directory.ListAsync(Uuid.CreateVersion4(), instanceId, 10, null, TestContext.Current.CancellationToken);

        // Assert
        var summary = Assert.Single(page.Items);
        Assert.Equal("accepted", summary.Status);
        Assert.Equal(3, summary.Revision);
        Assert.Equal(accepted.SnapshotId, summary.SnapshotId);
        Assert.Empty(otherTenant.Items);
    }

    [Fact]
    public async Task ShouldRejectOutOfOrderProjectionGivenChangeBeforeOpen()
    {
        // Arrange
        var directory = new FitzAccessPopulationDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var populationId = Uuid.CreateVersion4();
        var stream = new EventStreamAddress(tenantId.ToString(), AccessPopulation.Area, populationId.ToString());
        var recorded = new AccessPopulationFactsRecorded(tenantId, populationId, 2,
            AccessReviewFacts.Response(), Actor, DateTimeOffset.UtcNow,
            AccessReviewFacts.Provenance(stream, "RecordAccessPopulationFacts"), AccessReviewFacts.Response(),
            AccessReviewFacts.Response());

        // Act
        var failure = await Record.ExceptionAsync(() => ProjectAsync(directory, tenantId, recorded));

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
    }

    [Fact]
    public async Task ShouldAllowParticipantButRequirePermissionGivenManagementRequest()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var permissions = new RecordingPermissionAuthorizer(false);
        var authorizer = new AccessReviewAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), permissions);
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())], "BdgrzSession"));

        // Act
        var participant = await authorizer.AuthorizeAsync(new RequestContext<IAccessReviewRequest>(
            new GetAccessReviewCampaign(tenantId, Uuid.CreateVersion4()), actor), CancellationToken.None);
        var management = await authorizer.AuthorizeAsync(new RequestContext<IAccessReviewRequest>(
            new LaunchAccessReviewCampaign(Uuid.CreateVersion4(), tenantId, "Review", "Do it",
                DateTimeOffset.UtcNow.AddDays(1), []),
            actor), CancellationToken.None);
        var firmStaff = await new AccessReviewAuthorizer(new FixedMembershipDirectory(true, "firm_staff"),
                new ActiveTenant(), permissions)
            .AuthorizeAsync(new RequestContext<IAccessReviewRequest>(
                new GetAccessReviewCampaign(tenantId, Uuid.CreateVersion4()), actor), CancellationToken.None);
        var deprovisioned = await new AccessReviewAuthorizer(new FixedMembershipDirectory(true,
                isDeprovisioned: true), new ActiveTenant(), permissions)
            .AuthorizeAsync(new RequestContext<IAccessReviewRequest>(
                new GetAccessReviewCampaign(tenantId, Uuid.CreateVersion4()), actor), CancellationToken.None);

        // Assert
        Assert.True(participant.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(management.Error).Kind);
        Assert.Equal(RbacPermissions.AccessReviewManage, Assert.Single(permissions.Permissions));
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(firmStaff.Error).Kind);
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(deprovisioned.Error).Kind);
    }

    [Fact]
    public async Task ShouldGrantAccessReviewPermissionGivenTenantRegistration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme"));

        // Act
        await scenario.RunAsync<TenantRbacBootstrapReactor>(builder =>
            builder.AddReactor<TenantRbacBootstrapReactor>("TenantRbacBootstrap",
                EventStreamPattern.ForPattern("bdgrz", "tenants")), TestContext.Current.CancellationToken);

        // Assert
        var grants = scenario.SentRequests.OfType<AssignRolePermission>()
            .Where(grant => grant.Permission == RbacPermissions.AccessReviewManage).ToArray();
        Assert.Equal(2, grants.Length);
        Assert.Equal(new[] { BuiltInRbac.TenantAdministrationRoleId(tenantId),
            BuiltInRbac.ComplianceManagementRoleId(tenantId) }.Order(), grants.Select(grant => grant.RoleId).Order());
    }

    static async Task ProjectAsync(FitzAccessPopulationDirectory directory, Uuid tenantId,
        params DomainEvent[] events)
    {
        var identity = new CheckpointIdentity("AccessPopulationDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString(), "access-populations"));
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start));
        foreach (var ev in events)
            await directory.ApplyAsync(ev);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
}

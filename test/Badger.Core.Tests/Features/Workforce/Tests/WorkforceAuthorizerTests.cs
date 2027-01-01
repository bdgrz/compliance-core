using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Workforce.Contracts;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Authorizers;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Queries;
namespace Badger.Tests.Features.Workforce.Tests;

public sealed class WorkforceAuthorizerTests
{
    [Theory]
    [InlineData(false, true, "client_personnel", RequestErrorKind.NotFound)]
    [InlineData(true, false, "client_personnel", RequestErrorKind.Forbidden)]
    [InlineData(true, true, "firm_staff", RequestErrorKind.Forbidden)]
    public async Task ShouldDenyRosterGivenMissingMembershipGrantOrEngagement(bool member,
        bool permitted, string affiliation, RequestErrorKind expected)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var authorizer = new WorkforceAuthorizer(new FixedMembershipDirectory(member, affiliation),
            new ActiveTenant(), new RecordingPermissionAuthorizer(permitted));
        var context = new RequestContext<IWorkforceRequest>(new ListPeople(tenantId),
            BdgrzActor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(expected, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldRequireWorkforcePermissionGivenActiveTenantMember()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var permissions = new RecordingPermissionAuthorizer(true);
        var authorizer = new WorkforceAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), permissions);
        var context = new RequestContext<IWorkforceRequest>(
            new RecordPerson(Uuid.CreateVersion4(), tenantId, "Ada Lovelace"), BdgrzActor(userId));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(RbacPermissions.WorkforceManage, Assert.Single(permissions.Permissions));
        Assert.Equal(RbacIds.Member(tenantId, userId), Assert.Single(permissions.MemberIds));
    }

    [Fact]
    public async Task ShouldDenySuspendedMemberGivenHistoricalWorkforceGrant()
    {
        // Arrange
        var permissions = new RecordingPermissionAuthorizer(true);
        var authorizer = new WorkforceAuthorizer(new FixedMembershipDirectory(true, isSuspended: true),
            new ActiveTenant(), permissions);
        var context = new RequestContext<IWorkforceRequest>(new ListPeople(Uuid.CreateVersion4()),
            BdgrzActor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
        Assert.Empty(permissions.Permissions);
    }

    static ClaimsPrincipal BdgrzActor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));
}

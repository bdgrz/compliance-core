using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Services;
using Badger.Features.Tenants.Contracts;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class IndependenceOperationTests
{
    static readonly Uuid User = Uuid.CreateVersion4();
    static readonly Uuid Tenant = Uuid.CreateVersion4();
    static readonly IndependenceRuleContent Rules = new(12,
        [new("design", "impairing", "impairing")], "Synthetic source");
    static ClaimsPrincipal Actor => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", User.ToString())], "BdgrzSession"));

    [Theory]
    [InlineData(true, true, false, false, "client_personnel", true)]
    [InlineData(false, true, false, false, "client_personnel", false)]
    [InlineData(true, false, false, false, "client_personnel", false)]
    [InlineData(true, true, true, false, "client_personnel", false)]
    [InlineData(true, true, false, true, "client_personnel", false)]
    [InlineData(true, true, false, false, "firm_staff", false)]
    public async Task ShouldRequireExplicitClientAdministrationGivenMembershipState(bool permitted, bool member,
        bool suspended, bool deprovisioned, string affiliation, bool allowed)
    {
        // Arrange
        var permissions = new RecordingPermissionAuthorizer(permitted);
        var authorizer = new IndependenceAdministrationAuthorizer(permissions, new ActiveTenant(),
            new FixedMembershipDirectory(member, affiliation, suspended, deprovisioned));
        var request = new GetClientIndependenceHistory(Tenant);
        var context = new RequestContext<IIndependenceAdministrationRequest>(request, Actor);

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(allowed, result.IsSuccess);
        if (allowed)
        {
            Assert.Equal(RbacPermissions.TenantRbacManage, Assert.Single(permissions.Permissions));
            Assert.Equal(RbacIds.Member(Tenant, User), Assert.Single(permissions.MemberIds));
        }
    }

    [Fact]
    public async Task ShouldDenySystemAuthorityGivenClientBusinessHistoryRequest()
    {
        // Arrange
        var authorizer = new IndependenceAdministrationAuthorizer(new RecordingPermissionAuthorizer(true),
            new ActiveTenant(), new FixedMembershipDirectory(true));
        var context = new RequestContext<IIndependenceAdministrationRequest>(
            new GetClientIndependenceHistory(Tenant), RequestActor.System);

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Unauthorized, result.Error?.Kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRequireCurrentOperatorGivenDraftRuleAdministration(bool isOperator)
    {
        // Arrange
        var authorizer = new IndependenceRuleAdministrationAuthorizer(new OperatorAccess(isOperator));
        var context = new RequestContext<IIndependenceRuleAdministrationRequest>(
            new ReviseIndependenceRules(Uuid.CreateVersion4(), 0, Rules), Actor);

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(isOperator, result.IsSuccess);
    }

    [Fact]
    public async Task ShouldDenySystemAuthorityGivenDraftRuleAdministration()
    {
        // Arrange
        var authorizer = new IndependenceRuleAdministrationAuthorizer(new OperatorAccess(true));
        var context = new RequestContext<IIndependenceRuleAdministrationRequest>(
            new ReviseIndependenceRules(Uuid.CreateVersion4(), 0, Rules), RequestActor.System);

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Unauthorized, result.Error?.Kind);
    }

    sealed class OperatorAccess(bool allowed) : IPlatformOperatorAccess
    {
        public ValueTask<bool> IsOperatorAsync(Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(allowed);
    }
}

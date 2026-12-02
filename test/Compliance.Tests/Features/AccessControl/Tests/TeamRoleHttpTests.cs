using System.Globalization;
using Cntryl.Portia;
using Microsoft.AspNetCore.Http;
using Bdgrz.Compliance.Features.AccessControl;
using Bdgrz.Compliance.Features.AccessControl.Models;

namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

public sealed class TeamRoleHttpTests
{
    static readonly Uuid Tenant = Uuid.Parse("11f455d2-fb10-4f28-a157-23e18e706e70", CultureInfo.InvariantCulture);
    static readonly Uuid Team = Uuid.CreateVersion4();
    static readonly Uuid Role = Uuid.CreateVersion4();
    static readonly Uuid Scope = Uuid.Parse("22f455d2-fb10-4f28-a157-23e18e706e70", CultureInfo.InvariantCulture);

    [Fact]
    public void ShouldBindOrganizationDefaultGivenNoScopeParameters()
    {
        // Arrange
        var context = Request("?expected_revision=7");

        // Act
        var request = TeamRoleHttp.BindRemove(context);

        // Assert
        Assert.Equal(Tenant, request.TenantId);
        Assert.Equal(Team, request.TeamId);
        Assert.Equal(Role, request.RoleId);
        Assert.Equal(7UL, request.ExpectedRevision);
        Assert.Null(request.Scope);
    }

    [Theory]
    [InlineData("organization", AccessGrantScopeKind.Organization)]
    [InlineData("program", AccessGrantScopeKind.Program)]
    [InlineData("engagement", AccessGrantScopeKind.Engagement)]
    [InlineData("shared_resource", AccessGrantScopeKind.SharedResource)]
    public void ShouldBindExactAssignmentScopeGivenScopeParameters(string wireKind, AccessGrantScopeKind kind)
    {
        // Arrange
        var resource = kind == AccessGrantScopeKind.SharedResource ? "&scope_resource_type=data_flow" : "";
        var scopeId = kind == AccessGrantScopeKind.Organization ? Tenant : Scope;
        var context = Request($"?expected_revision=3&scope_kind={wireKind}&scope_id={scopeId}{resource}");

        // Act
        var request = TeamRoleHttp.BindRemove(context);

        // Assert
        Assert.Equal(new AccessGrantScope(kind, scopeId,
            kind == AccessGrantScopeKind.SharedResource ? "data_flow" : null), request.Scope);
        Assert.Equal(3UL, request.ExpectedRevision);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?expected_revision=-1")]
    [InlineData("?expected_revision=1&expected_revision=2")]
    [InlineData("?expected_revision=1&scope_kind=program")]
    [InlineData("?expected_revision=1&scope_id=bad")]
    [InlineData("?expected_revision=1&scope_kind=invalid&scope_id=bad")]
    [InlineData("?expected_revision=1&scope_resource_type=data_flow")]
    [InlineData("?expected_revision=1&scope_kind=application&scope_id=22f455d2-fb10-4f28-a157-23e18e706e70")]
    [InlineData("?expected_revision=1&scope_kind=system_instance&scope_id=22f455d2-fb10-4f28-a157-23e18e706e70")]
    [InlineData("?expected_revision=1&scope_kind=shared_resource&scope_id=22f455d2-fb10-4f28-a157-23e18e706e70&scope_resource_type=%20%20")]
    public void ShouldRejectIncompleteOrAmbiguousSelectionGivenInvalidQuery(string query)
    {
        // Arrange
        var context = Request(query);

        // Act
        var act = () => TeamRoleHttp.BindRemove(context);

        // Assert
        Assert.Throws<BadHttpRequestException>(act);
    }

    [Theory]
    [InlineData("shared_resource")]
    [InlineData("organization")]
    public void ShouldRejectWithoutBindingGivenScopeInconsistentWithItsKind(string kind)
    {
        // Arrange
        var context = Request($"?expected_revision=1&scope_kind={kind}&scope_id={Scope}");

        // Act
        var error = Record.Exception(() => TeamRoleHttp.BindRemove(context));

        // Assert
        Assert.IsType<BadHttpRequestException>(error);
    }

    [Fact]
    public void ShouldRejectMultipleTenantHeadersGivenAmbiguousRequestIdentity()
    {
        // Arrange
        var context = Request("?expected_revision=1");
        context.Request.Headers.Append("Tenant-Id", Uuid.CreateVersion4().ToString());

        // Act
        var act = () => TeamRoleHttp.BindRemove(context);

        // Assert
        Assert.Throws<BadHttpRequestException>(act);
    }

    static DefaultHttpContext Request(string query)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["Tenant-Id"] = Tenant.ToString();
        context.Request.RouteValues["team_id"] = Team.ToString();
        context.Request.RouteValues["role_id"] = Role.ToString();
        context.Request.QueryString = new QueryString(query);
        return context;
    }
}

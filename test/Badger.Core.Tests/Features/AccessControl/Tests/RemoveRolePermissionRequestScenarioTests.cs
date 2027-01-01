using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Handlers;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class RemoveRolePermissionRequestScenarioTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid RoleId = Uuid.CreateVersion4();
    const string Permission = RbacPermissions.ProgramManage;

    [Fact]
    public async Task ShouldRemoveCustomPermissionGivenAuthorizedOrganizationAdministrator()
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(allowed: true,
            portia => portia.AddRequestHandler<RemoveRolePermissionHandler>());
        await Seed(provider);

        await RequestScenario.For(provider)
            .GivenActor(RbacManagementServices.Actor())
            // Act
            .When(new RemoveRolePermission(TenantId, RoleId, Permission, 1), TestContext.Current.CancellationToken)
            // Assert
            .ExpectSuccess();
    }

    [Fact]
    public async Task ShouldDenyGivenAnActorWithoutTheTenantRbacManagePermission()
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(allowed: false,
            portia => portia.AddRequestHandler<RemoveRolePermissionHandler>());
        await Seed(provider);

        await RequestScenario.For(provider)
            .GivenActor(RbacManagementServices.Actor())
            // Act
            .When(new RemoveRolePermission(TenantId, RoleId, Permission, 1), TestContext.Current.CancellationToken)
            // Assert
            .ExpectDenied(RequestErrorKind.Forbidden)
            .ExpectNotHandled();
    }

    static Task Seed(ServiceProvider provider)
    {
        var commandId = RbacPermissionFacts.AssignmentId(TenantId, RoleId, Permission);
        return RbacManagementServices.SeedAsync(provider,
            new RolePermission(TenantId, RoleId, Permission, commandId),
            permission => permission.Assign(commandId, 0, RbacPermissionFacts.Actor));
    }
}

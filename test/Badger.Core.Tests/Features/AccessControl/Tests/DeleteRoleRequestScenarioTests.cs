using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Handlers;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class DeleteRoleRequestScenarioTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid RoleId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldDeleteADefinedRoleGivenTenantRbacManagePermission()
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(allowed: true,
            portia => portia.AddRequestHandler<DeleteRoleHandler>());
        await Seed(provider);

        await RequestScenario.For(provider)
            .GivenActor(RbacManagementServices.Actor())
            // Act
            .When(new DeleteRole(TenantId, RoleId), TestContext.Current.CancellationToken)
            // Assert
            .ExpectAuthorized()
            .ExpectHandled()
            .ExpectSuccess();
    }

    [Fact]
    public async Task ShouldDenyGivenAnActorWithoutTheTenantRbacManagePermission()
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(allowed: false,
            portia => portia.AddRequestHandler<DeleteRoleHandler>());
        await Seed(provider);

        await RequestScenario.For(provider)
            .GivenActor(RbacManagementServices.Actor())
            // Act
            .When(new DeleteRole(TenantId, RoleId), TestContext.Current.CancellationToken)
            // Assert
            .ExpectDenied(RequestErrorKind.Forbidden)
            .ExpectNotHandled();
    }

    static Task Seed(ServiceProvider provider) => RbacManagementServices.SeedAsync(provider,
        new Role(TenantId, RoleId), role => role.Define("Reviewer"));
}

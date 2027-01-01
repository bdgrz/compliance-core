using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Reactors;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class TenantSelfServiceActivationReactorTests
{
    [Fact]
    public async Task ShouldActivateCreatorAfterPrimaryDesignationGivenTransientRecovery()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        await SeedTenantAsync(scope.ServiceProvider, tenantId, creatorId,
            creatorIsAdministrator: true);
        var trigger = new PrimaryOrgAdminDesignated(tenantId, creatorId, Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var scenario = new ReactorScenario(new TenantId(tenantId.ToString()))
            .Given(trigger)
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The first administrator is still being provisioned.", isTransient: true)));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Act
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var running = scenario.RunAsync<TenantSelfServiceActivationReactor>(Configure(reader), deadline.Token);
        while (!scenario.SentRequests.Any(request => request is ActivateTenant) &&
               !running.IsCompleted)
            await Task.Delay(10, deadline.Token);
        scenario.RespondTo<ActivateTenant>(Result.Success);
        await running;

        // Assert
        Assert.Equal(2, scenario.SentRequests.Count(request => request is ActivateTenant
        {
            TenantId: var targetTenantId,
            FirstAdministratorUserId: var userId,
        } && targetTenantId == tenantId && userId == creatorId));
    }

    [Fact]
    public async Task ShouldReplayCreatorActivationAfterWorkerCancellationGivenTransientFailure()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        await SeedTenantAsync(scope.ServiceProvider, tenantId, creatorId,
            creatorIsAdministrator: true);
        var trigger = new PrimaryOrgAdminDesignated(tenantId, creatorId, Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var scenario = new ReactorScenario(new TenantId(tenantId.ToString()))
            .Given(trigger)
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The first administrator is still being provisioned.", isTransient: true)));
        var replay = new ReactorScenario(new TenantId(tenantId.ToString())).Given(trigger)
            .RespondTo<ActivateTenant>(Result.Success);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Act
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var running = scenario.RunAsync<TenantSelfServiceActivationReactor>(Configure(reader), cancellation.Token);
        while (!scenario.SentRequests.Any(request => request is ActivateTenant) &&
               !running.IsCompleted)
            await Task.Delay(10, cancellation.Token);
        cancellation.Cancel();
        var canceled = await Record.ExceptionAsync(() => running);
        await replay.RunAsync<TenantSelfServiceActivationReactor>(Configure(reader),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(canceled);
        Assert.Single(scenario.SentRequests, request => request is ActivateTenant);
        Assert.Single(replay.SentRequests, request => request is ActivateTenant);
    }

    [Fact]
    public async Task ShouldIgnoreOtherPrimaryGivenCreatorActivation()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        var otherUserId = Uuid.CreateVersion4();
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        await SeedTenantAsync(scope.ServiceProvider, tenantId, creatorId,
            creatorIsAdministrator: true);
        var scenario = new ReactorScenario(new TenantId(tenantId.ToString()))
            .Given(new PrimaryOrgAdminDesignated(tenantId, otherUserId, Uuid.CreateVersion4(), Uuid.CreateVersion4()));
        // Act
        await scenario.RunAsync<TenantSelfServiceActivationReactor>(Configure(
            scope.ServiceProvider.GetRequiredService<IAggregateReader>()), TestContext.Current.CancellationToken);

        // Assert
        Assert.DoesNotContain(scenario.SentRequests, request => request is ActivateTenant);
    }

    [Fact]
    public async Task ShouldIgnorePrimaryDesignationGivenHistoricalOperatorRegistration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var operatorId = Uuid.CreateVersion4();
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        await SeedTenantAsync(scope.ServiceProvider, tenantId, operatorId,
            creatorIsAdministrator: false);
        var scenario = new ReactorScenario(new TenantId(tenantId.ToString()))
            .Given(new PrimaryOrgAdminDesignated(tenantId, operatorId, Uuid.CreateVersion4(), Uuid.CreateVersion4()));
        // Act
        await scenario.RunAsync<TenantSelfServiceActivationReactor>(Configure(
            scope.ServiceProvider.GetRequiredService<IAggregateReader>()), TestContext.Current.CancellationToken);

        // Assert
        Assert.DoesNotContain(scenario.SentRequests, request => request is ActivateTenant);
    }

    [Fact]
    public async Task ShouldSkipHistoricalCreatorDesignationGivenAlreadyActivatedTenant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        await SeedTenantAsync(scope.ServiceProvider, tenantId, creatorId,
            creatorIsAdministrator: true, alreadyActivated: true);
        var scenario = new ReactorScenario(new TenantId(tenantId.ToString()))
            .Given(new PrimaryOrgAdminDesignated(tenantId, creatorId, Uuid.CreateVersion4(), Uuid.CreateVersion4()))
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The historical creator is no longer authorized.")));
        // Act
        await scenario.RunAsync<TenantSelfServiceActivationReactor>(Configure(
            scope.ServiceProvider.GetRequiredService<IAggregateReader>()), TestContext.Current.CancellationToken);

        // Assert
        Assert.DoesNotContain(scenario.SentRequests, request => request is ActivateTenant);
    }

    [Fact]
    public async Task ShouldSkipActivationGivenPrimaryCompletesBeforeSlug()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creator = Uuid.CreateVersion4();
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(creator, "Company", "company", creatorIsAdministrator: true).IsSuccess);
        await scope.ServiceProvider.GetRequiredService<IAggregateWriter>()
            .SaveAsync(tenant, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var scenario = new ReactorScenario(new TenantId(tenantId.ToString())).Given(new PrimaryOrgAdminDesignated(tenantId, creator,
            Uuid.CreateVersion4(), Uuid.CreateVersion4()));
        // Act
        await scenario.RunAsync<TenantSelfServiceActivationReactor>(Configure(
            scope.ServiceProvider.GetRequiredService<IAggregateReader>()), TestContext.Current.CancellationToken);

        // Assert
        Assert.DoesNotContain(scenario.SentRequests, request => request is ActivateTenant);
    }

    static Action<PortiaBuilder> Configure(IAggregateReader reader) => builder =>
    {
        builder.Services.AddLogging();
        builder.Services.AddSingleton(reader);
        builder.AddReactor<TenantSelfServiceActivationReactor>("TenantSelfServiceActivationV2",
            EventStreamPattern.ForTenant("primary-org-admins"));
    };

    static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddPortia();
        return services.BuildServiceProvider();
    }

    static async Task SeedTenantAsync(IServiceProvider services, Uuid tenantId, Uuid ownerId,
        bool creatorIsAdministrator, bool alreadyActivated = false)
    {
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(ownerId, "Acme", "acme",
            creatorIsAdministrator: creatorIsAdministrator).IsSuccess);
        Assert.True(tenant.ConfirmSlug("acme").IsSuccess);
        if (alreadyActivated)
        {
            Assert.True(tenant.Activate(ownerId, null).IsSuccess);
        }
        await services.GetRequiredService<IAggregateWriter>()
            .SaveAsync(tenant, new RequestDispatchContext(RequestActor.System));
    }
}

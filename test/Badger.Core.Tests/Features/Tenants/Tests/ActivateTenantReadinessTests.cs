using System.Globalization;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Processes.Models;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class ActivateTenantReadinessTests
{
    [Fact]
    public async Task ShouldRejectActivationPermanentlyGivenFirmStaffAdministrator()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<Badger.Features.Content.Contracts.IImmutableContentStore>(
            new Badger.Features.Content.Persistence.FitzKvImmutableContentStore(new Cntryl.Fitz.Testing.InMemoryKvClient()));
        services.AddScoped<Badger.Features.NativeOperations.Models.NativeOperationExecutor>();
        services.AddPortia()
            .AddRequestHandler<ActivateTenantHandler>()
            .AddRequestAuthorizer<ActivateTenantAuthorizer>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(creatorId, "Acme", "acme", creatorIsAdministrator: true).IsSuccess);
        Assert.True(tenant.ConfirmSlug("acme").IsSuccess);
        await writer.SaveAsync(tenant, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var member = new Member(tenantId, creatorId);
        Assert.True(member.Register("firm_staff").IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var assignment = new TeamMember(tenantId, BuiltInRbac.AdministratorsTeamId(tenantId),
            RbacIds.Member(tenantId, creatorId));
        Assert.True(assignment.Assign().IsSuccess);
        await writer.SaveAsync(assignment, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>()
            .SendAsync(new ActivateTenant(Uuid.CreateVersion4(), tenantId, creatorId), RequestActor.System, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error.Kind);
        Assert.False(result.Error.IsTransient);
        Assert.False((await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Tenant(tenantId), TestContext.Current.CancellationToken)).IsActive);
    }

    [Fact]
    public async Task ShouldCheckpointLaterAdministratorActivationGivenAlreadyActiveTenant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<Badger.Features.Content.Contracts.IImmutableContentStore>(
            new Badger.Features.Content.Persistence.FitzKvImmutableContentStore(new Cntryl.Fitz.Testing.InMemoryKvClient()));
        services.AddScoped<Badger.Features.NativeOperations.Models.NativeOperationExecutor>();
        services.AddPortia()
            .AddRequestHandler<ActivateTenantHandler>()
            .AddRequestAuthorizer<ActivateTenantAuthorizer>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(creatorId, "Active", "active-tenant",
            creatorIsAdministrator: true).IsSuccess);
        Assert.True(tenant.ConfirmSlug("active-tenant").IsSuccess);
        Assert.True(tenant.Activate(creatorId, null).IsSuccess);
        await writer.SaveAsync(tenant, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);

        // Act
        var recovery = await scope.ServiceProvider.GetRequiredService<IRequestBus>()
            .SendAsync(new ActivateTenant(Uuid.CreateVersion4(), tenantId, Uuid.CreateVersion4(), "recovery@example.com"),
                RequestActor.System, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(recovery.IsSuccess);
        Assert.True((await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Tenant(tenantId), TestContext.Current.CancellationToken)).IsActive);
    }

    [Fact]
    public async Task ShouldCheckpointActivationGivenRejectedSlugWithoutAdministratorProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<Badger.Features.Content.Contracts.IImmutableContentStore>(
            new Badger.Features.Content.Persistence.FitzKvImmutableContentStore(new Cntryl.Fitz.Testing.InMemoryKvClient()));
        services.AddScoped<Badger.Features.NativeOperations.Models.NativeOperationExecutor>();
        services.AddPortia()
            .AddRequestHandler<ActivateTenantHandler>()
            .AddRequestAuthorizer<ActivateTenantAuthorizer>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(creatorId, "Rejected", "rejected",
            creatorIsAdministrator: true).IsSuccess);
        Assert.True(tenant.RejectSlug("rejected").IsSuccess);
        await writer.SaveAsync(tenant, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>()
            .SendAsync(new ActivateTenant(Uuid.CreateVersion4(), tenantId, creatorId), RequestActor.System, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False((await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Tenant(tenantId), TestContext.Current.CancellationToken)).IsActive);
    }

    [Fact]
    public async Task ShouldActivateFromPrimarySourcesGivenAbsentAuthorizationProjections()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(new Cntryl.Fitz.Testing.InMemoryKvClient()));
        services.AddScoped<NativeOperationExecutor>();
        services.AddPortia().AddRequestHandler<ActivateTenantHandler>().AddRequestAuthorizer<ActivateTenantAuthorizer>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var context = new RequestDispatchContext(RequestActor.System);
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(creatorId, "Acme", "acme", creatorIsAdministrator: true).IsSuccess);
        Assert.True(tenant.ConfirmSlug("acme").IsSuccess);
        await writer.SaveAsync(tenant, context, TestContext.Current.CancellationToken);
        var member = new Member(tenantId, creatorId);
        Assert.True(member.Register().IsSuccess);
        await writer.SaveAsync(member, context, TestContext.Current.CancellationToken);
        var designation = Uuid.CreateVersion4();
        var primaries = new PrimaryOrgAdmins(tenantId, designation);
        Assert.True(primaries.Designate(designation, creatorId, member.MembershipEpisodeId).IsSuccess);
        await writer.SaveAsync(primaries, context, TestContext.Current.CancellationToken);

        // Act: a reservation alone is not a completed primary designation.
        var pending = await bus.SendAsync(new ActivateTenant(Uuid.CreateVersion4(), tenantId, creatorId), RequestActor.System, TestContext.Current.CancellationToken);
        Assert.True(member.MarkPrimary(designation, member.MembershipEpisodeId).IsSuccess);
        await writer.SaveAsync(member, context, TestContext.Current.CancellationToken);
        var markedOnly = await bus.SendAsync(new ActivateTenant(Uuid.CreateVersion4(), tenantId, creatorId), RequestActor.System, TestContext.Current.CancellationToken);
        primaries = await reader.HydrateAsync(new PrimaryOrgAdmins(tenantId), TestContext.Current.CancellationToken);
        Assert.True(primaries.RecordOutcome(designation, creatorId, member.MembershipEpisodeId, null).IsSuccess);
        await writer.SaveAsync(primaries, context, TestContext.Current.CancellationToken);
        var completed = await bus.SendAsync(new ActivateTenant(Uuid.CreateVersion4(), tenantId, creatorId), RequestActor.System, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(pending.IsSuccess);
        Assert.True(pending.Error.IsTransient);
        Assert.False(markedOnly.IsSuccess);
        Assert.True(markedOnly.Error.IsTransient);
        Assert.True(completed.IsSuccess, completed.Error?.Message);
        Assert.True((await reader.HydrateAsync(new Tenant(tenantId), TestContext.Current.CancellationToken)).IsActive);
    }

}

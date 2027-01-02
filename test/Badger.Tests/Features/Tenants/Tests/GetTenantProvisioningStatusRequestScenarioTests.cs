using System.Security.Claims;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class GetTenantProvisioningStatusRequestScenarioTests
{
    [Fact]
    public async Task ShouldReturnRejectedStatusGivenCreatorRegistrationLosesSlugClaim()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        await using var provider = BuildProvider();
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(creatorId, "Acme", "acme", creatorIsAdministrator: true).IsSuccess);
        Assert.True(tenant.RejectSlug("acme").IsSuccess);
        Assert.True(tenant.IsRegistered);
        await using (var scope = provider.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IAggregateWriter>()
                .SaveAsync(tenant, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);

        // Act
        var scenario = await RequestScenario.For(provider)
            .GivenActor(BdgrzActor(creatorId))
            .When(new GetTenantProvisioningStatus(tenantId), TestContext.Current.CancellationToken).ExpectAuthorized()
            .ExpectHandled()
            .ExpectSuccess();

        // Assert
        Assert.Equal(new TenantProvisioningStatusView(tenantId, "rejected", "slug_unavailable"), scenario.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReturnProvisioningStatusGivenCreatorBeforeMembershipAndGrantProjection(bool confirmed)
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        var tenant = RegisteredTenant(creatorId);
        if (confirmed)
            Assert.True(tenant.ConfirmSlug("acme").IsSuccess);
        await using var provider = BuildProvider();
        await SaveAsync(provider, tenant);

        // Act
        var result = await ReadAsync(provider, tenant.Id, creatorId);

        // Assert
        Assert.Equal(new TenantProvisioningStatusView(tenant.Id, "provisioning", null), result.Value);
    }

    [Fact]
    public async Task ShouldReturnCompletedStatusGivenCreatorActivationCompleted()
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        var tenant = CompletedTenant(creatorId);
        await using var provider = BuildProvider(projectedWorkspaceAccess: false);
        await SaveAsync(provider, tenant);

        // Act
        var result = await ReadAsync(provider, tenant.Id, creatorId);
        var privateRead = await RequestScenario.For(provider)
            .GivenActor(BdgrzActor(creatorId))
            .When(new GetTenant(tenant.Id), TestContext.Current.CancellationToken).ExpectDenied(RequestErrorKind.NotFound)
            .ExpectNotHandled();

        // Assert
        Assert.Equal(new TenantProvisioningStatusView(tenant.Id, "completed", null), result.Value);
        Assert.False(privateRead.IsSuccess);
    }

    [Fact]
    public async Task ShouldReturnCompletedStatusGivenHistoricalSelfServiceRegistrationWithoutActivationFence()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        await using var provider = BuildProvider();
        await SeedHistoricalAsync(provider, tenantId, creatorId);

        // Act
        var result = await ReadAsync(provider, tenantId, creatorId);

        // Assert
        Assert.Equal(new TenantProvisioningStatusView(tenantId, "completed", null), result.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRetainCompletedStatusGivenTenantSuspendedAfterInitialActivation(bool historical)
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        var tenantId = Uuid.CreateVersion4();
        await using var provider = BuildProvider();
        var tenant = await SeedCompletedAsync(provider, tenantId, creatorId, historical);
        Assert.True(tenant.Suspend(Uuid.CreateVersion4(), "Temporarily suspended", DateTimeOffset.UtcNow).IsSuccess);
        await SaveAsync(provider, tenant);

        // Act
        var result = await ReadAsync(provider, tenantId, creatorId);

        // Assert
        Assert.False(tenant.IsActive);
        Assert.Equal(new TenantProvisioningStatusView(tenantId, "completed", null), result.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRetainCompletedStatusGivenSlugSurrenderAfterInitialProvisioning(bool historical)
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        var tenantId = Uuid.CreateVersion4();
        await using var provider = BuildProvider();
        var tenant = await SeedCompletedAsync(provider, tenantId, creatorId, historical);
        Assert.True(tenant.RequestSlugSurrender("acme").IsSuccess);
        Assert.True(tenant.ConfirmSlugSurrender("acme").IsSuccess);
        await SaveAsync(provider, tenant);

        // Act
        var result = await ReadAsync(provider, tenantId, creatorId);

        // Assert
        Assert.False(tenant.IsActive);
        Assert.True(tenant.IsRegistered);
        Assert.Equal(new TenantProvisioningStatusView(tenantId, "completed", null), result.Value);
    }

    [Fact]
    public async Task ShouldHideProvisioningStatusGivenDifferentCanonicalUserOrMissingTenant()
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        var foreignId = Uuid.CreateVersion4();
        var tenant = RegisteredTenant(creatorId);
        await using var provider = BuildProvider(projectedWorkspaceAccess: true, operatorAccess: true);
        await SaveAsync(provider, tenant);
        var actor = BdgrzActor(foreignId);
        ((ClaimsIdentity)actor.Identity!).AddClaim(new Claim("role", "administrator"));

        // Act
        var foreign = await RequestScenario.For(provider)
            .GivenActor(actor)
            .When(new GetTenantProvisioningStatus(tenant.Id), TestContext.Current.CancellationToken).ExpectDenied(RequestErrorKind.NotFound)
            .ExpectNotHandled();
        var missing = await RequestScenario.For(provider)
            .GivenActor(actor)
            .When(new GetTenantProvisioningStatus(Uuid.CreateVersion4()), TestContext.Current.CancellationToken).ExpectDenied(RequestErrorKind.NotFound)
            .ExpectNotHandled();

        // Assert
        Assert.NotNull(missing.Error);
        Assert.NotNull(foreign.Error);
        Assert.Equal((missing.Error.Kind, missing.Error.Message, missing.Error.IsTransient),
            (foreign.Error.Kind, foreign.Error.Message, foreign.Error.IsTransient));
        Assert.Equal("The tenant was not found.", foreign.Error.Message);
    }

    [Fact]
    public async Task ShouldHideProvisioningStatusGivenLegacyOperatorCreatedRegistration()
    {
        // Arrange
        var operatorId = Uuid.CreateVersion4();
        var tenant = new Tenant(Uuid.CreateVersion4());
        Assert.True(tenant.Register(operatorId, "Acme", "acme").IsSuccess);
        await using var provider = BuildProvider(projectedWorkspaceAccess: true, operatorAccess: true);
        await SaveAsync(provider, tenant);

        // Act
        var legacy = await RequestScenario.For(provider)
            .GivenActor(BdgrzActor(operatorId))
            .When(new GetTenantProvisioningStatus(tenant.Id), TestContext.Current.CancellationToken).ExpectDenied(RequestErrorKind.NotFound)
            .ExpectNotHandled();
        var missing = await RequestScenario.For(provider)
            .GivenActor(BdgrzActor(operatorId))
            .When(new GetTenantProvisioningStatus(Uuid.CreateVersion4()), TestContext.Current.CancellationToken).ExpectDenied(RequestErrorKind.NotFound)
            .ExpectNotHandled();

        // Assert
        Assert.NotNull(missing.Error);
        Assert.NotNull(legacy.Error);
        Assert.Equal((missing.Error.Kind, missing.Error.Message, missing.Error.IsTransient),
            (legacy.Error.Kind, legacy.Error.Message, legacy.Error.IsTransient));
        Assert.Equal("The tenant was not found.", legacy.Error.Message);
    }

    [Theory]
    [InlineData("anonymous")]
    [InlineData("external")]
    [InlineData("malformed")]
    [InlineData("empty")]
    [InlineData("zero")]
    [InlineData("unauthenticated")]
    [InlineData("system")]
    [InlineData("canonical_system")]
    public async Task ShouldRejectProvisioningStatusGivenActorWithoutCanonicalUser(string actorKind)
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        var tenant = RegisteredTenant(creatorId);
        await using var provider = BuildProvider();
        await SaveAsync(provider, tenant);
        var actor = actorKind switch
        {
            "anonymous" => RequestActor.Anonymous,
            "system" => RequestActor.System,
            "canonical_system" => RequestActor.CreateSystem(creatorId.ToString(), "bdgrz"),
            "external" => new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("iss", "external"), new Claim("sub", creatorId.ToString())], "External")),
            "unauthenticated" => new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("iss", "bdgrz"), new Claim("sub", creatorId.ToString())])),
            _ => new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("iss", "bdgrz"), new Claim("sub", actorKind switch
                {
                    "malformed" => "invalid-user-id",
                    "zero" => Uuid.Empty.ToString(),
                    _ => string.Empty,
                })], "BdgrzSession")),
        };

        // Act
        var result = await RequestScenario.For(provider)
            .GivenActor(actor)
            .When(new GetTenantProvisioningStatus(tenant.Id), TestContext.Current.CancellationToken).ExpectDenied(RequestErrorKind.Unauthorized)
            .ExpectNotHandled();

        // Assert
        Assert.False(result.IsSuccess);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldPreserveEventHistoryGivenRepeatedProvisioningStatusReads(bool rejected)
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        var tenant = rejected ? RegisteredTenant(creatorId) : CompletedTenant(creatorId);
        if (rejected)
            Assert.True(tenant.RejectSlug("acme").IsSuccess);
        var dispatched = new List<IRequestBase>();
        await using var provider = BuildProvider(dispatched: dispatched);
        await SaveAsync(provider, tenant);
        var before = await HistoryAsync(provider, tenant);

        // Act
        var first = await ReadAsync(provider, tenant.Id, creatorId);
        var second = await ReadAsync(provider, tenant.Id, creatorId);
        var after = await HistoryAsync(provider, tenant);

        // Assert
        Assert.Equal(first.Value, second.Value);
        Assert.Equal(before, after);
        Assert.Equal(2, dispatched.Count);
        Assert.All(dispatched, request => Assert.IsType<GetTenantProvisioningStatus>(request));
    }

    static ServiceProvider BuildProvider(bool? projectedWorkspaceAccess = null, bool operatorAccess = false,
        List<IRequestBase>? dispatched = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddPortia()
            .AddRequestHandler<GetTenantProvisioningStatusHandler>()
            .AddRequestAuthorizer<GetTenantProvisioningStatusAuthorizer>();
        if (projectedWorkspaceAccess is { } allowed)
        {
            var access = new ProjectedAccess(allowed);
            services.AddSingleton<IPlatformOperatorAccess>(new FixedOperatorAccess { AllowAll = operatorAccess });
            services.AddSingleton<ITenantMembershipDirectoryReader>(access);
            services.AddSingleton<ITenantActivity>(access);
            services.AddSingleton<IPermissionAuthorizer>(access);
            services.AddSingleton<ITenantDirectoryReader>(access);
            services.AddPortia()
                .AddRequestHandler<GetTenantHandler>()
                .AddRequestAuthorizer<GetTenantAuthorizer>();
        }
        if (dispatched is not null)
        {
            var bus = services.Last(descriptor => descriptor.ServiceType == typeof(IRequestBus));
            services.Remove(bus);
            services.Add(new ServiceDescriptor(typeof(IRequestBus), provider => new RecordingBus(
                (IRequestBus)(bus.ImplementationInstance ?? bus.ImplementationFactory?.Invoke(provider) ??
                    ActivatorUtilities.CreateInstance(provider, bus.ImplementationType!)), dispatched), bus.Lifetime));
        }
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    static async Task<Result<TenantProvisioningStatusView>> ReadAsync(ServiceProvider provider,
        Uuid tenantId, Uuid creatorId) => await RequestScenario.For(provider)
        .GivenActor(BdgrzActor(creatorId))
        .When(new GetTenantProvisioningStatus(tenantId))
        .ExpectAuthorized()
        .ExpectHandled()
        .ExpectSuccess();

    static Tenant RegisteredTenant(Uuid creatorId, Uuid? tenantId = null)
    {
        var tenant = new Tenant(tenantId ?? Uuid.CreateVersion4());
        Assert.True(tenant.Register(creatorId, "Acme", "acme", creatorIsAdministrator: true).IsSuccess);
        return tenant;
    }

    static Tenant CompletedTenant(Uuid creatorId, Uuid? tenantId = null)
    {
        var tenant = RegisteredTenant(creatorId, tenantId);
        Assert.True(tenant.ConfirmSlug("acme").IsSuccess);
        Assert.True(tenant.Activate(creatorId, null).IsSuccess);
        return tenant;
    }

    static async Task SaveAsync(ServiceProvider provider, Tenant tenant)
    {
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAggregateWriter>()
            .SaveAsync(tenant, new RequestDispatchContext(RequestActor.System));
    }

    static async Task SeedHistoricalAsync(ServiceProvider provider, Uuid tenantId, Uuid creatorId)
    {
        var json = $$"""{"tenant_id":"{{tenantId}}","owner_user_id":"{{creatorId}}","name":"Acme","slug":"acme","creator_is_administrator":true}""";
        var registered = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.TenantRegistered);
        Assert.NotNull(registered);
        Assert.False(registered.ActivationRequired);
        await provider.GetRequiredService<IEventStore>().AppendAsync(new Tenant(tenantId).Stream, 0,
            [DomainEventSeed.Attach(registered, tenantId, 1),
                DomainEventSeed.Attach(TenantFacts.Confirmed(tenantId, "acme"), tenantId, 2)]);
    }

    static async Task<Tenant> SeedCompletedAsync(ServiceProvider provider, Uuid tenantId,
        Uuid creatorId, bool historical)
    {
        if (historical)
            await SeedHistoricalAsync(provider, tenantId, creatorId);
        else
            await SaveAsync(provider, CompletedTenant(creatorId, tenantId));
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(new Tenant(tenantId));
    }

    static async Task<DomainEvent[]> HistoryAsync(ServiceProvider provider, Tenant tenant)
    {
        var history = new List<DomainEvent>();
        await foreach (var record in provider.GetRequiredService<IEventStore>().ReadAsync(tenant.Stream, 0))
            history.Add(record.Event);
        return history.ToArray();
    }

    static ClaimsPrincipal BdgrzActor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));

    /// <summary>Handles requests with the real bus and records every dispatch, including any sent by a handler.</summary>
    sealed class RecordingBus(IRequestBus inner, List<IRequestBase> dispatched) : IRequestBus
    {
        public RequestDispatchContext CreateContext(ClaimsPrincipal actor, RequestMetadata? metadata = null) =>
            inner.CreateContext(actor, metadata);

        public ValueTask<Result> AuthorizeAsync(IRequestBase request, RequestDispatchContext context,
            CancellationToken ct = default) => inner.AuthorizeAsync(request, context, ct);

        public ValueTask<Result> DispatchAsync(IRequest request, RequestDispatchContext context,
            CancellationToken ct = default)
        {
            dispatched.Add(request);
            return inner.DispatchAsync(request, context, ct);
        }

        public ValueTask<Result<TOut>> DispatchAsync<TOut>(IRequest<TOut> request, RequestDispatchContext context,
            CancellationToken ct = default)
        {
            dispatched.Add(request);
            return inner.DispatchAsync(request, context, ct);
        }

        public IAsyncEnumerable<TOut> DispatchStreamAsync<TOut>(IStreamRequest<TOut> request,
            RequestDispatchContext context, CancellationToken ct = default)
        {
            dispatched.Add(request);
            return inner.DispatchStreamAsync(request, context, ct);
        }
    }

    sealed class ProjectedAccess(bool allowed) : ITenantMembershipDirectoryReader, ITenantActivity,
        IPermissionAuthorizer, ITenantDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId,
            CancellationToken ct = default) => ValueTask.FromResult<TenantMembershipView?>(allowed
            ? new TenantMembershipView(userId, Uuid.Parse(tenantId, System.Globalization.CultureInfo.InvariantCulture))
            : null);

        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(allowed);

        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<TenantMembershipView>([], null));

        public ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default) =>
            ValueTask.FromResult(allowed);

        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(allowed);

        public ValueTask<TenantView?> GetAsync(Uuid tenantId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantView?>(allowed ? new TenantView(tenantId, "Acme", "acme") : null);

        public ValueTask<Page<TenantView>> ListAsync(int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantView>([], null));
    }
}

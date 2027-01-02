using System.Security.Claims;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Handlers;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Projectors;
using Badger.Features.Incidents.Queries;
using Badger.Features.Incidents.Rules;
using Badger.Features.SourceFacts.Readers;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
namespace Badger.Tests.Features.Incidents.Tests;

public sealed class ComplianceIncidentCompositionTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldListProjectedIncidentGivenTheComposedProjectorHasCaughtUp()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var incident = new ComplianceIncidentRules(tenant, program, Uuid.CreateVersion4());
        Assert.Null(incident.Record(new ComplianceIncidentContent(null, null, null, null, "Production credential incident",
            "Exact incident chronology", "security", "high", Now.AddHours(-2), Now.AddHours(-1), Uuid.CreateVersion4(),
            true, false, [Uuid.CreateVersion4()], "confidential", []), Uuid.CreateVersion4(), "Recorder", Now));
        await using var fixture = CreateFixture();
        await using var scope = fixture.Services.CreateAsyncScope();
        await IncidentSeeds.WriteAsync(scope.ServiceProvider.GetRequiredService<IAggregateWriter>(),
            scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), incident);
        var handler = ActivatorUtilities.CreateInstance<ListComplianceIncidentsHandler>(scope.ServiceProvider);
        var context = new RequestContext<ListComplianceIncidents>(new(tenant, program, 10), new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())], "BdgrzSession")));

        // Act
        _ = await fixture.RunProcessorUntilIdleAsync<ComplianceIncidentDirectoryProjector>(new TenantId(tenant.ToString()), ct);
        var result = await handler.HandleAsync(context, ct);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(incident.Id, Assert.Single(result.Value.Items).ComplianceIncidentId);
    }

    static ApplicationFixture CreateFixture() => new(builder =>
    {
        var services = builder.Services;
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment());
        _ = services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Cassie:ConnectionString"] = "Host=127.0.0.1"
        }).Build(), developerAuthentication: true);
        var events = new ReceiptTrackingEventStore(new InMemoryEventStore(), TimeProvider.System);
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddSingleton<INativeEventReceiptReader>(events);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton<IPermissionAuthorizer>(new DeniedPermissions());
    });

    sealed class DeniedPermissions : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenant, Uuid user, Uuid member, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(false);
    }

    sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "compliance";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

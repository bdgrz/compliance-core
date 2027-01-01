using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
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
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Programs.Tests;

[Trait("Category", "WebIntegration")]
public sealed class ProductClientServiceNativeHttpTests
{
    [Fact]
    public async Task ShouldReturnOriginalRegistrationAndUnitBytesGivenRetirementAndCurrentAuthorization()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync();
        var body = Value("Payroll");
        using var first = await fixture.Client.PutAsJsonAsync(fixture.CreatePath +
            $"?tenant_id={Uuid.CreateVersion4()}&program_id={Uuid.CreateVersion4()}&service_id={Uuid.CreateVersion4()}", body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var original = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var revision = fixture.Path + $"/revisions/{Uuid.CreateVersion4()}";
        using var revised = await fixture.Client.PutAsJsonAsync(revision, new { expected_revision = 1, name = "Second", purpose = "Monthly payroll", owner_reference = "Operations" }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        var retirement = fixture.Path + $"/retirements/{Uuid.CreateVersion4()}";
        var retireBody = new { expected_revision = 2, rationale = "Service ended" };
        using var firstRetire = await fixture.Client.PutAsJsonAsync(retirement, retireBody, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, firstRetire.StatusCode);

        // Act
        using var createReplay = await fixture.Client.PutAsJsonAsync(fixture.CreatePath, body, cancellationToken: TestContext.Current.CancellationToken);
        using var retireReplay = await fixture.Client.PutAsJsonAsync(retirement, retireBody, cancellationToken: TestContext.Current.CancellationToken);
        fixture.Permissions.Allowed = false;
        using var denied = await fixture.Client.PutAsJsonAsync(retirement, retireBody, cancellationToken: TestContext.Current.CancellationToken);
        var history = await fixture.HistoryAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, createReplay.StatusCode);
        Assert.Equal(original, await createReplay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var registration = JsonDocument.Parse(original);
        Assert.Equal(fixture.Service.ToString(), registration.RootElement.GetProperty("service_id").GetString());
        Assert.Equal("{}", await revised.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("{}", await firstRetire.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, retireReplay.StatusCode);
        Assert.Equal(await firstRetire.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), await retireReplay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(3, history.Facts.Count);
        Assert.False(history.Owner.IsActive);
        Assert.All(history.Facts.OfType<IProductClientServiceFact>(), fact =>
        {
            Assert.Equal(fixture.Tenant, fact.TenantId);
            Assert.Equal(fixture.Program, fact.ProgramId);
            Assert.Equal(fixture.Service, fact.ServiceId);
        });
    }

    [Fact]
    public async Task ShouldRejectChangedIntentGivenSameServiceCreationIdentity()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync();
        using var first = await fixture.Client.PutAsJsonAsync(fixture.CreatePath, Value("Payroll"), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // Act
        using var changed = await fixture.Client.PutAsJsonAsync(fixture.CreatePath, Value("Other"), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Single((await fixture.HistoryAsync()).Facts);
    }

    [Theory]
    [InlineData("empty-id")]
    [InlineData("invalid-id")]
    [InlineData("invalid-body")]
    public async Task ShouldRejectMalformedRequiredIdentityOrBodyGivenServiceMutation(string invalid)
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync();
        var path = invalid switch
        {
            "empty-id" => $"/api/v1/tenants/{fixture.Tenant}/programs/{fixture.Program}/client-services/{Uuid.Empty}",
            "invalid-id" => fixture.Path + "/revisions/not-a-uuid",
            _ => fixture.CreatePath,
        };
        using var body = new StringContent(invalid == "invalid-body" ? "{" :
            "{\"name\":\"Payroll\",\"purpose\":\"Process payroll\",\"owner_reference\":\"Operations\"}", Encoding.UTF8, "application/json");

        // Act
        using var response = await fixture.Client.PutAsync(path, body, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await fixture.HistoryAsync()).Facts);
    }

    static object Value(string name) => new { name, purpose = "Process payroll", owner_reference = "Operations" };

    sealed class Fixture : IAsyncDisposable
    {
        readonly WebApplicationFactory<global::Program> _factory;
        readonly InMemoryEventStore _events = new();
        public HttpClient Client { get; }
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid Service { get; } = Uuid.CreateVersion4();
        public MutablePermissions Permissions { get; } = new();
        public string Path => $"/api/v1/tenants/{Tenant}/client-services/{Service}";
        public string CreatePath => $"/api/v1/tenants/{Tenant}/programs/{Program}/client-services/{Service}";

        public Fixture()
        {
            _factory = new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
                builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
                builder.UseSetting("Fitz:ApplicationName", "product-client-service-native-http");
                builder.ConfigureServices(services =>
                {
                    foreach (var descriptor in services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                        descriptor.ImplementationType?.Name != "ComplianceReadinessLifecycle").ToArray())
                        services.Remove(descriptor);
                    services.RemoveAll<IEventStore>();
                    services.RemoveAll<IDomainEventReader>();
                    services.AddSingleton<IEventStore>(_events);
                    services.AddSingleton<IDomainEventReader>(_events);
                    services.RemoveAll<IKvClient>();
                    services.AddSingleton<IKvClient>(new InMemoryKvClient());
                    services.RemoveAll<ITenantMembershipDirectoryReader>();
                    services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(true));
                    services.RemoveAll<ITenantActivity>();
                    services.AddSingleton<ITenantActivity, ActiveTenant>();
                    services.RemoveAll<IPermissionAuthorizer>();
                    services.AddSingleton<IPermissionAuthorizer>(Permissions);
                    services.RemoveAll<IAccessGrantPermissionAuthorizer>();
                    services.AddSingleton<IAccessGrantPermissionAuthorizer>(provider =>
                        new PermissionBackedAccessGrantPermissionAuthorizer(provider.GetRequiredService<IPermissionAuthorizer>()));
                });
            });
            Client = _factory.CreateClient();
        }

        public async Task SeedAsync()
        {
            using var login = await Client.PostAsJsonAsync("/api/v1/developer-user-sessions", new { email_address = "product-client-service@example.test" });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            await using var scope = _factory.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var rules = new ProgramRules(Tenant, Program);
            Assert.Null(rules.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null),
                Uuid.CreateVersion4(), "Program author", DateTimeOffset.UtcNow));
            await ProgramSeeds.WriteAsync(services.GetRequiredService<IAggregateReader>(), services.GetRequiredService<IAggregateWriter>(),
                services.GetRequiredService<IDomainEventReader>(), services.GetRequiredService<IImmutableContentStore>(), rules);
        }

        public async Task<ProductClientServiceHistorySnapshot> HistoryAsync()
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ProductClientServiceReader>().HistoryAsync(Tenant, Service);
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _factory.DisposeAsync();
        }
    }

    sealed class MutablePermissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }

    sealed class ActiveTenant : ITenantActivity
    {
        public ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default) => ValueTask.FromResult(true);
    }
}

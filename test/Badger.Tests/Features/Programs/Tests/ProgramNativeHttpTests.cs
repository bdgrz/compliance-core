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
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Criteria.Services;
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
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Programs.Tests;

[Trait("Category", "WebIntegration")]
public sealed class ProgramNativeHttpTests
{
    [Fact]
    public async Task ShouldReplayOriginalCreationAndUnitBytesGivenLaterRevisionAndCurrentAuthorization()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAsync();
        var request = new { name = "SOC 2", plan = Plan() };
        var path = fixture.Path + $"?tenant_id={Uuid.CreateVersion4()}&program_id={Uuid.CreateVersion4()}";
        using var first = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(path, request, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var original = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var command = Uuid.CreateVersion4();
        var revisionPath = $"/v1/revisions/{command}";
        using var revision = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(revisionPath, new { program_id = fixture.Program.ToString(), expected_revision = 1, name = "Later", plan = Plan() }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revision.StatusCode);

        // Act
        using var retry = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(fixture.Path, request, cancellationToken: TestContext.Current.CancellationToken);
        using var revisionRetry = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(revisionPath, new { program_id = fixture.Program.ToString(), expected_revision = 1, name = "Later", plan = Plan() }, cancellationToken: TestContext.Current.CancellationToken);
        fixture.Permissions.Allowed = false;
        using var denied = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(fixture.Path, request, cancellationToken: TestContext.Current.CancellationToken);
        var history = await fixture.HistoryAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal("application/json", retry.Content.Headers.ContentType?.MediaType);
        Assert.Equal(original, await retry.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var registration = JsonDocument.Parse(original);
        Assert.Equal(fixture.Program.ToString(), registration.RootElement.GetProperty("program_id").GetString());
        Assert.Equal("{}", await revision.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, revisionRetry.StatusCode);
        Assert.Equal(await revision.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), await revisionRetry.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(2, history.Facts.Count);
        Assert.All(history.Facts.OfType<IProgramFact>(), fact =>
        {
            Assert.Equal(fixture.Tenant, fact.TenantId);
            Assert.Equal(fixture.Program, fact.ProgramId);
        });
    }

    [Fact]
    public async Task ShouldPersistNoChangeReceiptGivenIdentifiedCriteriaSelectionAndExactRetry()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAsync();
        using var creation = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(fixture.Path, new { name = "SOC 2", plan = Plan() }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, creation.StatusCode);
        var edition = CriteriaCatalog.Platform.Edition.EditionId;
        var firstPath = $"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}";
        var secondPath = $"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}";
        var body = new { program_id = fixture.Program.ToString(), expected_revision = 1, edition_id = edition };
        using var first = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(firstPath, body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // Act
        using var noChange = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(secondPath, body, cancellationToken: TestContext.Current.CancellationToken);
        using var retry = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(secondPath, body, cancellationToken: TestContext.Current.CancellationToken);
        var history = await fixture.HistoryAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, noChange.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal("{}", await noChange.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(await noChange.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), await retry.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, history.Owner.Revision);
        Assert.Equal(3UL, history.Owner.NativeSequence);
        Assert.Equal(0, Assert.IsType<ProgramCriteriaEditionSelected>(history.Facts[2]).ChangeCount);
        Assert.Equal(1, Assert.IsType<ProgramCriteriaEditionSelected>(history.Facts[1]).ChangeCount);
    }

    [Fact]
    public async Task ShouldRejectChangedAuthoredIntentGivenExistingProgramIdentity()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAsync();
        using var creation = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(fixture.Path, new { name = "SOC 2", plan = Plan() }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, creation.StatusCode);

        // Act
        using var changed = await fixture.Client.ForTenant(fixture.Tenant).PutAsJsonAsync(fixture.Path, new { name = "Different", plan = Plan() }, cancellationToken: TestContext.Current.CancellationToken);
        var history = await fixture.HistoryAsync();

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Single(history.Facts);
    }

    [Theory]
    [InlineData("empty-id")]
    [InlineData("invalid-id")]
    [InlineData("invalid-body")]
    public async Task ShouldRejectInvalidRequiredIdentityOrBodyGivenProgramWriteRoute(string invalid)
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAsync();
        var path = invalid switch
        {
            "empty-id" => $"/v1/programs/{Uuid.Empty}",
            "invalid-id" => "/v1/revisions/not-a-uuid",
            _ => fixture.Path,
        };
        using var body = new StringContent(invalid == "invalid-body" ? "{" : "{\"name\":\"SOC 2\",\"plan\":{}}", Encoding.UTF8, "application/json");

        // Act
        using var response = await fixture.Client.ForTenant(fixture.Tenant).PutAsync(path, body, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await fixture.HistoryAsync()).Facts);
    }

    static ProgramPlan Plan() => new(null, null, null, null, null, null);

    sealed class Fixture : IAsyncDisposable
    {
        readonly WebApplicationFactory<global::Program> _factory;
        readonly InMemoryEventStore _events = new();
        public HttpClient Client { get; }
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public string Path => $"/v1/programs/{Program}";
        public MutablePermissions Permissions { get; } = new();

        public Fixture()
        {
            _factory = new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
                builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
                builder.UseSetting("Fitz:ApplicationName", "program-native-http-tests");
                builder.ConfigureServices(services =>
                {
                    InMemoryWebHost.RemoveInfrastructure(services);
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

        public async Task LoginAsync()
        {
            using var login = await Client.PostAsJsonAsync("/v1/developer-user-sessions", new { email_address = "program-native@example.test" });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        public async Task<ProgramHistorySnapshot> HistoryAsync()
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ProgramReader>().HistoryAsync(Tenant, Program);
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

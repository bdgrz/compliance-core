using System.Net;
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
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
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
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Risks.Tests;

[Trait("Category", "WebIntegration")]
public sealed class RiskDraftHttpTests
{
    [Fact]
    public async Task ShouldReplayOriginal200BytesAndRequireCurrentGrantGivenRiskDraftWritesAfterLaterState()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.InitializeAsync();
        var id = RiskDraft.IdFor(fixture.Tenant, fixture.Program, "R-HTTP");
        var creation = new CreateRiskDraft(id, fixture.Tenant, fixture.Program, "R-HTTP", "Original title", "Scenario", "Effect");
        using var first = await fixture.CreateAsync(creation);
        var firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var revision = new ReviseRiskDraft(Uuid.CreateVersion4(), fixture.Tenant, fixture.Program, id, 1, "First revision", "Scenario", "Effect");
        using var revised = await fixture.ReviseAsync(revision);
        using var later = await fixture.ReviseAsync(revision with { CommandId = Uuid.CreateVersion4(), ExpectedRevision = 2, Title = "Later state" });

        // Act
        using var creationReplay = await fixture.CreateAsync(creation);
        using var revisionReplay = await fixture.ReviseAsync(revision);
        using var conflict = await fixture.ReviseAsync(revision with { Title = "Different authored intent" });
        fixture.Permissions.Allowed = false;
        using var deniedReplay = await fixture.ReviseAsync(revision);

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        Assert.Equal(HttpStatusCode.OK, later.StatusCode);
        Assert.Equal(HttpStatusCode.OK, creationReplay.StatusCode);
        Assert.Equal(firstBody, await creationReplay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, revisionReplay.StatusCode);
        Assert.Equal("{}", await revised.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("{}", await revisionReplay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedReplay.StatusCode);
        Assert.Equal(3, await fixture.CountAsync(id));
    }

    [Fact]
    public async Task ShouldRefuseMissingTypedRevisionIdentityGivenProductionRiskRoute()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.InitializeAsync();
        var id = RiskDraft.IdFor(fixture.Tenant, fixture.Program, "R-MISSING-ID");
        using var created = await fixture.CreateAsync(new CreateRiskDraft(id, fixture.Tenant, fixture.Program, "R-MISSING-ID", "Title", "Scenario", "Effect"));

        // Act
        using var missing = await fixture.PutBodyAsync($"/{id}/draft", "{\"expected_revision\":1,\"title\":\"Changed\",\"scenario\":\"Scenario\",\"potential_effect\":\"Effect\"}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(1, await fixture.CountAsync(id));
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly WebApplicationFactory<global::Program> _factory;
        readonly HttpClient _client;
        readonly InMemoryEventStore _events = new();
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public MutablePermissions Permissions { get; } = new();
        public Fixture()
        {
            _factory = new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
                builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
                builder.UseSetting("Fitz:ApplicationName", "risk-draft-native-http-tests");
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
                    services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(Permissions));
                });
            });
            _client = _factory.CreateClient();
        }
        public async Task InitializeAsync()
        {
            using var loginBody = new StringContent("{\"email_address\":\"risk-native-http@example.com\"}", Encoding.UTF8, "application/json");
            using var login = await _client.PostAsync("/api/v1/developer-user-sessions", loginBody);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            await using var scope = _factory.Services.CreateAsyncScope();
            var program = new ProgramRules(Tenant, Program);
            Assert.Null(program.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null), Uuid.CreateVersion4(), "Program author", DateTimeOffset.UtcNow));
            await ProgramSeeds.WriteAsync(scope.ServiceProvider.GetRequiredService<IAggregateReader>(),
                scope.ServiceProvider.GetRequiredService<IAggregateWriter>(),
                scope.ServiceProvider.GetRequiredService<IDomainEventReader>(),
                scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), program);
        }
        public Task<HttpResponseMessage> CreateAsync(CreateRiskDraft request) => PutBodyAsync($"/{request.RiskId}", JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.CreateRiskDraft));
        public Task<HttpResponseMessage> ReviseAsync(ReviseRiskDraft request) => PutBodyAsync($"/{request.RiskId}/draft", JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.ReviseRiskDraft));
        public async Task<HttpResponseMessage> PutBodyAsync(string suffix, string json)
        {
            using var body = new StringContent(json, Encoding.UTF8, "application/json");
            return await _client.PutAsync($"/api/v1/tenants/{Tenant}/programs/{Program}/risks{suffix}", body);
        }
        public async Task<int> CountAsync(Uuid risk)
        {
            var count = 0;
            await foreach (var record in _events.ReadAsync(EventStreamPattern.ForPattern(Tenant.ToString(), RiskDraft.Area, risk.ToString()), EventCursor.Start, CancellationToken.None))
                if (!record.Event.Metadata.IsAudit)
                    count++;
            return count;
        }
        public async ValueTask DisposeAsync() { _client.Dispose(); await _factory.DisposeAsync(); }
    }
    sealed class ActiveTenant : ITenantActivity
    {
        public ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default) => ValueTask.FromResult(true);
    }
    sealed class MutablePermissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission, CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }
}

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Cntryl.Fitz;
using Cntryl.Cassie.Commands;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Workforce.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class MemberPresentationE2ETests(BrokerStackFixture broker) : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRetainAuthorizedMemberPresentationGivenSourceChangesAndHostReplay(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-member-presentation-{Guid.NewGuid():N}";
        IHost? worker = null;
        if (splitHosts)
        {
            worker = BuildWorker(applicationName);
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
        try
        {
            Uuid operatorId;
            await using (var seedFactory = E2EAppFactory.Create(broker, applicationName))
            {
                using var operatorClient = seedFactory.CreateClient();
                operatorId = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(operatorClient,
                    "member-presentation-operator@example.com"), CultureInfo.InvariantCulture);
            }
            await using var factory = E2EAppFactory.Create(broker, applicationName)
                .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                    services.AddSingleton(new PlatformOperatorAuthority([operatorId]))));
            var previousMode = TestHostMode.Current;
            HttpClient owner;
            HttpClient outsider;
            try
            {
                TestHostMode.Set(splitHosts ? "api" : "in-process");
                owner = factory.CreateClient();
                outsider = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }
            using (owner)
            using (outsider)
            {
                var email = $"member-presentation-{Guid.NewGuid():N}@example.com";
                var userIdText = await TenantInvitationTestSupport.LoginAsync(owner, email);
                var userId = Uuid.Parse(userIdText, CultureInfo.InvariantCulture);
                await TenantInvitationTestSupport.LoginAsync(outsider, $"member-outsider-{Guid.NewGuid():N}@example.com");
                await TenantInvitationTestSupport.VerifyEmailAsync(factory, owner, userIdText, email,
                    worker?.Services.GetRequiredService<MockEmailChallengeDelivery>());
                var tenantId = await CreateTenantAsync(owner);
                var paths = new[]
                {
                    $"/v1/members/{userId}", "/v1/members?limit=1",
                    $"/v1/teams/{BuiltInRbac.AdministratorsTeamId(tenantId)}/members?limit=1",
                };
                await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);

                // Act
                await ObserveProfileAsync(factory.Services, userId, "Provider member");
                await AssertReadsAsync(owner.ForTenant(tenantId), paths, userId, "Provider member", email);
                using var created = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/people/{Guid.NewGuid():D}", new
                {
                    display_name = "Roster member",
                    work_email = "unverified-roster@example.test",
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, created.StatusCode);
                var personId = (await ReadAsync(created)).GetProperty("person_id").GetString();
                using var correlated = await owner.ForTenant(tenantId).PutAsync($"/v1/person-member-links/{Guid.NewGuid():D}?person_id={personId}&user_id={userId}", null, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, correlated.StatusCode);
                await AssertReadsAsync(owner.ForTenant(tenantId), paths, userId, "Roster member", email);
                var otherTenant = await CreateTenantAsync(owner);
                await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, otherTenant);
                await AssertReadsAsync(owner.ForTenant(otherTenant),
                    [$"/v1/members/{userId}"], userId, "Provider member", email);
                using var alienPerson = await owner.ForTenant(otherTenant).GetAsync($"/v1/people/{personId}", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NotFound, alienPerson.StatusCode);
                using var revised = await owner.ForTenant(tenantId).PostAsJsonAsync($"/v1/people/{personId}/detail-changes/{Guid.NewGuid():D}", new { expected_revision = 2, display_name = "Roster renamed" }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
                await AssertReadsAsync(owner.ForTenant(tenantId), paths, userId, "Roster renamed", email);
                await ObserveProfileAsync(factory.Services, userId, "Provider renamed");
                await AssertReadsAsync(owner.ForTenant(tenantId), paths, userId, "Roster renamed", email);
                using var unlinked = await owner.ForTenant(tenantId).PutAsync($"/v1/person-member-unlinks/{Guid.NewGuid():D}?person_id={personId}&user_id={userId}", null, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, unlinked.StatusCode);
                await AssertReadsAsync(owner.ForTenant(tenantId), paths, userId, "Provider renamed", email);
                await ObserveProfileAsync(factory.Services, userId, null);
                await AssertReadsAsync(owner.ForTenant(tenantId), paths, userId, email, email);
                await using var mcp = await McpScenario.ConnectAsync(owner, new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                var mcpMember = await mcp.When("bdgrz.tenant.member.get", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId.ToString(),
                    ["user_id"] = userId.ToString(),
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                var mcpBody = Assert.IsType<JsonElement>(mcpMember.StructuredJson).GetProperty("result");
                Assert.Equal(email, mcpBody.GetProperty("display_name").GetString());
                Assert.Equal(email, mcpBody.GetProperty("verified_email_address").GetString());

                // Assert
                foreach (var path in paths)
                {
                    using var denied = await outsider.ForTenant(tenantId).GetAsync(path, Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
                    Assert.DoesNotContain(email, await denied.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
                }
                await AssertReadsAsync(owner.ForTenant(otherTenant),
                    [$"/v1/members/{userId}"], userId, email, email);

                if (splitHosts)
                {
                    // Clear only the two derived presentation resources in this class's isolated
                    // broker. Keep all source, membership, email and authority data unchanged.
                    await worker!.StopAsync(TestContext.Current.CancellationToken);
                    worker.Dispose();
                    worker = null;
                    await using (var scope = factory.Services.CreateAsyncScope())
                    {
                        var client = scope.ServiceProvider.GetRequiredService<IKvClient>();
                        var capture = new RouteCapture(client);
                        await ClearPersonProjectionAsync(scope.ServiceProvider, tenantId);
                        _ = await new FitzPlatformUserDirectory(capture).ReadAsync(userId, TestContext.Current.CancellationToken);
                        await ClearProjectionAsync(client, capture.LastRoute!, "kv://bdgrz/platform-user-directory-v2/projection-");
                    }
                    await ObserveProfileAsync(factory.Services, userId, "After worker restart");
                    worker = BuildWorker(applicationName);
                    await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    await AssertReadsAsync(owner.ForTenant(tenantId), paths, userId, "After worker restart", email);
                    using var replayedPerson = await owner.ForTenant(tenantId).GetAsync($"/v1/people/{personId}?minimum_revision=4", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, replayedPerson.StatusCode);
                    Assert.Equal("Roster renamed", (await ReadAsync(replayedPerson)).GetProperty("display_name").GetString());
                }
            }
        }
        finally
        {
            if (worker is not null)
            {
                await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                worker.Dispose();
            }
        }
    }

    static async Task ObserveProfileAsync(IServiceProvider services, Uuid userId, string? name)
    {
        // Synthetic authenticated provider/session proofs exercise the actual identity handlers
        // and persisted broker source; they do not claim an external provider's operating evidence.
        await using var scope = services.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var provider = new ClaimsIdentity(
            [new("iss", "https://member-provider.example.test"), new("sub", userId.ToString()),
                new("email", $"unverified-provider-{userId}@example.test")], "oidc");
        if (name is not null)
            provider.AddClaim(new Claim("name", name));
        var session = new ClaimsIdentity([new("iss", "bdgrz"), new("sub", userId.ToString())], "BdgrzSession");
        var linked = await new LinkOidcProviderIdentityHandler(executor).HandleAsync(
            new RequestContext<LinkOidcProviderIdentity>(new LinkOidcProviderIdentity(),
                new ClaimsPrincipal([provider, session])), CancellationToken.None);
        Assert.True(linked.IsSuccess);
        Assert.Equal(userId, linked.Value.UserId);
        var continued = await new ContinueWithOidcProviderHandler(new UserIdentityContinuation(executor)).HandleAsync(
            new RequestContext<ContinueWithOidcProvider>(new ContinueWithOidcProvider(),
                new ClaimsPrincipal(provider)), CancellationToken.None);
        Assert.True(continued.IsSuccess);
        Assert.Equal(userId, continued.Value.UserId);
    }

    static async Task AssertReadsAsync(TenantHttpClient client, string[] paths, Uuid userId,
        string name, string email)
    {
        foreach (var path in paths)
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            JsonElement member = default;
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await client.GetAsync(path);
                Assert.True(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict,
                    $"{path}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}");
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    var body = await ReadAsync(response);
                    var items = body.TryGetProperty("items", out var page) ? page.EnumerateArray().ToArray() : [body];
                    member = items.SingleOrDefault(item => item.TryGetProperty("user_id", out var id) &&
                        id.GetString() == userId.ToString());
                    if (member.ValueKind == JsonValueKind.Object &&
                        member.TryGetProperty("display_name", out var display) && display.GetString() == name)
                        break;
                }
                await Task.Delay(250);
            }
            Assert.Equal(JsonValueKind.Object, member.ValueKind);
            Assert.Equal(name, member.GetProperty("display_name").GetString());
            Assert.Equal(email, member.GetProperty("verified_email_address").GetString());
            Assert.False(member.TryGetProperty("personal_contact", out _));
        }
    }

    static async Task<Uuid> CreateTenantAsync(HttpClient client)
    {
        using var created = await client.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Member presentation tenant",
            legal_name = "Member presentation legal entity",
            slug = $"member-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return Uuid.Parse((await ReadAsync(created)).GetProperty("tenant_id").GetString()!, CultureInfo.InvariantCulture);
    }

    static async Task ClearPersonProjectionAsync(IServiceProvider services, Uuid tenantId)
    {
        var database = services.GetRequiredService<CassieProjectionDatabase>();
        await using var projection = new PersonProjectionScope(database);
        var key = projection.Key(tenantId);
        await using var connection = await database.DataSource.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.Parameters.Add(new CassieParameter { ParameterName = "scope", Value = key });
        command.CommandText = "DELETE FROM workforce_people WHERE projection_key = @scope";
        _ = await command.ExecuteNonQueryAsync();
        command.CommandText = "DELETE FROM portia_projection_checkpoints WHERE identity = @scope";
        _ = await command.ExecuteNonQueryAsync();
    }

    sealed class PersonProjectionScope(CassieProjectionDatabase database)
        : CassieProjectionStore(database, "PersonDirectoryV2")
    {
        public string Key(Uuid tenantId) => GetProjectionKey(new CheckpointIdentity("PersonDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString(), "people")));
    }

    static async Task ClearProjectionAsync(IKvClient client, string route, string prefix)
    {
        Assert.StartsWith(prefix, route, StringComparison.Ordinal);
        await using var tx = await client.BeginAsync(route, KvMode.ReadWrite);
        await tx.DeleteRangeAsync(ReadOnlyMemory<byte>.Empty, new byte[] { byte.MaxValue });
        await tx.CommitAsync(KvDurability.Sync);
    }

    IHost BuildWorker(string applicationName)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Development" });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        return builder.Build();
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync())).RootElement.Clone();

    sealed class RouteCapture(IKvClient inner) : IKvClient
    {
        public string? LastRoute { get; private set; }

        public Task<IKvTransaction> BeginAsync(string route,
            KvMode mode = KvMode.ReadWrite, CancellationToken ct = default)
        {
            LastRoute = route;
            return inner.BeginAsync(route, mode, ct);
        }

        public Task<KvSubscription> SubscribeAsync(string pattern, CancellationToken ct = default) =>
            inner.SubscribeAsync(pattern, ct);
    }
}

using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
using Badger.Features.Workforce.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Workforce.Tests;

[Trait("Category", "WebIntegration")]
public sealed class PersonNativeHttpTests
{
    [Fact]
    public async Task ShouldReturnOriginalPerson200GivenCanonicalCreationRouteAndDifferentQueryIdentities()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var person = Uuid.CreateVersion4();
        var route = Fixture.Route(person);
        const string json = "{\"display_name\":\"Grace\",\"work_email\":\"grace@example.com\"}";

        // Act
        using var first = await fixture.PutAsync(route, json);
        using var retry = await fixture.PutAsync(route + $"?person_id={Uuid.CreateVersion4()}&tenant_id={Uuid.CreateVersion4()}", json);
        var original = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var replay = await retry.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(first.StatusCode == HttpStatusCode.OK, original);
        Assert.True(retry.StatusCode == HttpStatusCode.OK, replay);
        Assert.Equal(original, replay);
        using var body = JsonDocument.Parse(original);
        Assert.Equal(person.ToString(), body.RootElement.GetProperty("person_id").GetString());
        Assert.Equal(1UL, (await fixture.OwnerAsync(person)).Version);
    }

    [Fact]
    public async Task ShouldReturnOriginalTypedUnit200GivenConsumedRevisionAndLaterPersonChange()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var person = Uuid.CreateVersion4();
        using var created = await fixture.PutAsync(Fixture.Route(person), "{\"display_name\":\"Grace\"}");
        Assert.True(created.StatusCode == HttpStatusCode.OK, await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var route = Fixture.Route(person) + $"/detail-changes/{Uuid.CreateVersion4()}";
        const string json = "{\"expected_revision\":1,\"display_name\":\"Grace Hopper\"}";
        using var first = await fixture.MutateAsync("details", route, json);
        var original = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(first.StatusCode == HttpStatusCode.OK, original);
        using var later = await fixture.MutateAsync("details", Fixture.Route(person) + $"/detail-changes/{Uuid.CreateVersion4()}",
            "{\"expected_revision\":2,\"display_name\":\"Rear Admiral Grace Hopper\"}");
        Assert.True(later.StatusCode == HttpStatusCode.OK, await later.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        // Act
        using var retry = await fixture.MutateAsync("details", route, json);
        var replay = await retry.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.StatusCode == HttpStatusCode.OK, replay);
        Assert.Equal(original, replay);
        using var body = JsonDocument.Parse(original);
        Assert.Equal(JsonValueKind.Object, body.RootElement.ValueKind);
        Assert.Empty(body.RootElement.EnumerateObject());
        Assert.Equal(3, (await fixture.OwnerAsync(person)).Revision);
        Assert.Equal(3UL, (await fixture.OwnerAsync(person)).Version);
    }

    [Fact]
    public async Task ShouldLeavePersonUnchangedGivenRemovedGenericRevisionRoute()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var person = Uuid.CreateVersion4();
        using var created = await fixture.PutAsync(Fixture.Route(person), "{\"display_name\":\"Grace\"}");
        Assert.True(created.StatusCode == HttpStatusCode.OK, await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        // Act
        using var result = await fixture.PutAsync(Fixture.Route(person) + $"/revisions/{Uuid.CreateVersion4()}",
            "{\"expected_revision\":1,\"display_name\":\"Grace Hopper\"}");

        // Assert
        Assert.True(result.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed,
            await result.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var owner = await fixture.OwnerAsync(person);
        Assert.Equal(1, owner.Revision);
        Assert.Equal(1UL, owner.Version);
    }

    [Fact]
    public async Task ShouldExposeOnlyNamedDetailsWriterGivenPublicMcpPersonCommands()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var person = Uuid.CreateVersion4();
        using var created = await fixture.PutAsync(Fixture.Route(person), "{\"display_name\":\"Grace\"}");
        Assert.True(created.StatusCode == HttpStatusCode.OK, await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        await using var tooling = ProviderHttpMcpTests.CreateMcpFactory().WithWebHostBuilder(fixture.Configure);
        using var client = tooling.CreateClient();
        await fixture.JoinAsync(await McpHostSession.SignInAsync(client, tooling.Services, "person-native-mcp-client"));
        await using var mcp = await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);
        var arguments = new Dictionary<string, object?>
        {
            ["command_id"] = Uuid.CreateVersion4().ToString(),
            ["tenant_id"] = fixture.TenantId.ToString(),
            ["person_id"] = person.ToString(),
            ["expected_revision"] = 1L,
            ["display_name"] = "Grace Hopper",
        };

        // Act
        var tools = await mcp.ListTools(TestContext.Current.CancellationToken);
        var changed = await mcp.When("bdgrz.workforce.person.details.change", arguments, TestContext.Current.CancellationToken).ExpectSuccess();
        var retry = await mcp.When("bdgrz.workforce.person.details.change", arguments, TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        Assert.DoesNotContain(tools, tool => tool.Name == "bdgrz.workforce.person.revise");
        Assert.True(Assert.Single(tools, tool => tool.Name == "bdgrz.workforce.person.details.change").Idempotent);
        var original = Assert.IsType<JsonElement>(changed.StructuredJson).GetProperty("result");
        var replay = Assert.IsType<JsonElement>(retry.StructuredJson).GetProperty("result");
        Assert.Equal(original.GetRawText(), replay.GetRawText());
        Assert.Empty(original.EnumerateObject());
        var owner = await fixture.OwnerAsync(person);
        Assert.Equal(2, owner.Revision);
        Assert.Equal(2UL, owner.Version);
    }

    [Fact]
    public async Task ShouldRejectConflictingIdentityAndReauthorizeGivenAcceptedPersonHttpCreation()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var person = Uuid.CreateVersion4();
        var route = Fixture.Route(person);
        const string json = "{\"display_name\":\"Grace\"}";
        using var accepted = await fixture.PutAsync(route, json);
        Assert.True(accepted.StatusCode == HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        // Act
        using var conflict = await fixture.PutAsync(route, $$"""{"person_id":"{{Uuid.CreateVersion4()}}","display_name":"Grace"}""");
        using var missing = await fixture.PutAsync("/v1/people", json);
        fixture.Permissions.Allowed = false;
        using var denied = await fixture.PutAsync(route, json);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, conflict.StatusCode);
        Assert.True(missing.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(1UL, (await fixture.OwnerAsync(person)).Version);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly InMemoryEventStore _events = new();
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid UserId { get; private set; }
        public AttestWorkforceManagementWallTests.Permissions Permissions { get; } = new();
        public WebApplicationFactory<global::Program> Factory { get; private set; } = null!;
        public HttpClient Client { get; private set; } = null!;
        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture();
            fixture.Factory = ProviderHttpMcpTests.CreateFactory().WithWebHostBuilder(fixture.Configure);
            fixture.Client = fixture.Factory.CreateClient();
            await fixture.JoinAsync(Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(fixture.Client, "person-native-client@example.test"), CultureInfo.InvariantCulture));
            return fixture;
        }
        public Task JoinAsync(Uuid userId)
        {
            UserId = userId;
            return ProgramManagementServices.SeedAsync(Factory.Services, new Member(TenantId, userId), member => member.Register());
        }
        public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEventStore>();
                services.RemoveAll<IDomainEventReader>();
                services.AddSingleton<IEventStore>(_events);
                services.AddSingleton<IDomainEventReader>(_events);
                services.RemoveAll<IPermissionAuthorizer>();
                services.AddSingleton<IPermissionAuthorizer>(Permissions);
                services.RemoveAll<ITenantActivity>();
                services.AddSingleton<ITenantActivity, ActiveTenant>();
                services.RemoveAll<ITenantMembershipDirectoryReader>();
                services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships(this));
            });
        public static string Route(Uuid person) => $"/v1/people/{person}";
        public Task<HttpResponseMessage> PutAsync(string route, string json) => Client.ForTenant(TenantId).PutAsync(route, new StringContent(json, Encoding.UTF8, "application/json"));
        public Task<HttpResponseMessage> MutateAsync(string kind, string route, string json) => kind == "details"
            ? Client.ForTenant(TenantId).PostAsync(route, new StringContent(json, Encoding.UTF8, "application/json"))
            : PutAsync(route, json);
        public async Task<Person> OwnerAsync(Uuid id)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(new Person(TenantId, id));
        }
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
        }
    }
    sealed class Memberships(Fixture fixture) : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(tenantId == fixture.TenantId.ToString() && userId == fixture.UserId
                ? new(userId, fixture.TenantId, "client_personnel", false) : null);
        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(tenantId == fixture.TenantId.ToString() && userId == fixture.UserId);
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}

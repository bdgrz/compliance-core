using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Bdgrz.Compliance.Tests.E2E;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.Tenants.Contracts;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.AdvisorCollaboration.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Authorizers;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Providers.Projections;
using Bdgrz.Compliance.Features.SourceFacts.Readers;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Readers;
using Bdgrz.Compliance.Features.Workforce.Aggregates;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.Workforce.Tests;

[Trait("Category", "WebIntegration")]
public sealed class PersonNativeHttpTests
{
    [Fact]
    public async Task ShouldReturnOriginalPerson200GivenCanonicalCreationRouteAndDifferentQueryIdentities()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var person = Uuid.CreateVersion4();
        var route = fixture.Route(person);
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

    [Theory]
    [InlineData("details")]
    [InlineData("correlation")]
    public async Task ShouldReturnOriginalTypedUnit200GivenConsumedRevisionAndLaterPersonChange(string kind)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var person = Uuid.CreateVersion4();
        using var created = await fixture.PutAsync(fixture.Route(person), "{\"display_name\":\"Grace\"}");
        Assert.True(created.StatusCode == HttpStatusCode.OK, await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var route = kind == "details" ? fixture.Route(person) + $"/detail-changes/{Uuid.CreateVersion4()}" :
            fixture.Route(person) + $"/membership-correlations/{Uuid.CreateVersion4()}";
        var json = kind == "details" ? "{\"expected_revision\":1,\"display_name\":\"Grace Hopper\"}" :
            $$"""{"expected_revision":1,"user_id":"{{fixture.UserId}}"}""";
        using var first = await fixture.MutateAsync(kind, route, json);
        var original = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(first.StatusCode == HttpStatusCode.OK, original);
        using var later = await fixture.MutateAsync("details", fixture.Route(person) + $"/detail-changes/{Uuid.CreateVersion4()}",
            "{\"expected_revision\":2,\"display_name\":\"Rear Admiral Grace Hopper\"}");
        Assert.True(later.StatusCode == HttpStatusCode.OK, await later.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        // Act
        using var retry = await fixture.MutateAsync(kind, route, json);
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
        using var created = await fixture.PutAsync(fixture.Route(person), "{\"display_name\":\"Grace\"}");
        Assert.True(created.StatusCode == HttpStatusCode.OK, await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        // Act
        using var result = await fixture.PutAsync(fixture.Route(person) + $"/revisions/{Uuid.CreateVersion4()}",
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
        using var created = await fixture.PutAsync(fixture.Route(person), "{\"display_name\":\"Grace\"}");
        Assert.True(created.StatusCode == HttpStatusCode.OK, await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        await using var mcp = await McpScenario.ConnectAsync(fixture.Client, new Uri(fixture.Client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);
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
        var route = fixture.Route(person);
        const string json = "{\"display_name\":\"Grace\"}";
        using var accepted = await fixture.PutAsync(route, json);
        Assert.True(accepted.StatusCode == HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        // Act
        using var conflict = await fixture.PutAsync(route, $$"""{"person_id":"{{Uuid.CreateVersion4()}}","display_name":"Grace"}""");
        using var missing = await fixture.PutAsync($"/api/v1/tenants/{fixture.TenantId}/people", json);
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
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid UserId { get; private set; }
        public AttestWorkforceManagementWallTests.Permissions Permissions { get; } = new();
        public WebApplicationFactory<global::Program> Factory { get; private set; } = null!;
        public HttpClient Client { get; private set; } = null!;
        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture();
            var events = new InMemoryEventStore();
            fixture.Factory = ProviderHttpMcpTests.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEventStore>();
                services.RemoveAll<IDomainEventReader>();
                services.AddSingleton<IEventStore>(events);
                services.AddSingleton<IDomainEventReader>(events);
                services.RemoveAll<IPermissionAuthorizer>();
                services.AddSingleton<IPermissionAuthorizer>(fixture.Permissions);
                services.RemoveAll<ITenantActivity>();
                services.AddSingleton<ITenantActivity, ActiveTenant>();
                services.RemoveAll<ITenantMembershipDirectoryReader>();
                services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships(fixture));
            }));
            fixture.Client = fixture.Factory.CreateClient();
            fixture.UserId = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(fixture.Client, "person-native-client@example.test"), CultureInfo.InvariantCulture);
            await ProgramManagementServices.SeedAsync(fixture.Factory.Services, new Member(fixture.TenantId, fixture.UserId), member => member.Register());
            return fixture;
        }
        public string Route(Uuid person) => $"/api/v1/tenants/{TenantId}/people/{person}";
        public Task<HttpResponseMessage> PutAsync(string route, string json) => Client.PutAsync(route, new StringContent(json, Encoding.UTF8, "application/json"));
        public Task<HttpResponseMessage> MutateAsync(string kind, string route, string json) => kind == "details"
            ? Client.PostAsync(route, new StringContent(json, Encoding.UTF8, "application/json"))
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

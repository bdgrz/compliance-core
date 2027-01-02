using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.UserIdentities.Readers;
using Badger.Tests.E2E;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Host.Mcp;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "WebIntegration")]
public sealed class FirmStaffTransportTests
{
    [Fact]
    public async Task ShouldAcknowledgeWith202AndReplayExactBodyGivenRegisterRoute()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAndSeedAsync(factory, client);
        var staff = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();

        // Act
        using var first = await client.PutAsync($"/v1/system/firm-staff/{staff}",
            Body(user, "attest"), cancellationToken: TestContext.Current.CancellationToken);
        var firstText = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var retried = await client.PutAsync($"/v1/system/firm-staff/{staff}",
            Body(user, "attest"), cancellationToken: TestContext.Current.CancellationToken);
        var retryText = await retried.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var changed = await client.PutAsync($"/v1/system/firm-staff/{staff}",
            Body(user, "advisory"), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        Assert.Equal(firstText, retryText);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        using var document = JsonDocument.Parse(firstText);
        Assert.Equal(staff.ToString(), document.RootElement.GetProperty("operation_id").GetString());
        Assert.Equal($"/api/v1/platform/operations/{staff}", document.RootElement.GetProperty("status_url").GetString());
        Assert.Equal($"/api/v1/platform/operations/{staff}", first.Headers.Location?.OriginalString);
        Assert.True(document.RootElement.TryGetProperty("accepted_at", out _));
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", HttpStatusCode.BadRequest)]
    [InlineData("malformed", HttpStatusCode.BadRequest)]
    public async Task ShouldRejectGivenMissingOrMalformedRouteIdentity(string staff, HttpStatusCode expected)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAndSeedAsync(factory, client);

        // Act
        using var response = await client.PutAsync($"/v1/system/firm-staff/{staff}",
            Body(Uuid.CreateVersion4(), "attest"), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task ShouldReturnOriginalViewGivenStatusRouteRetriedAfterLaterChange()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAndSeedAsync(factory, client);
        var staff = Uuid.CreateVersion4();
        using var accepted = await client.PutAsync($"/v1/system/firm-staff/{staff}",
            Body(Uuid.CreateVersion4(), "attest"), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        await FirmStaffFacts.RunProcessAsync(factory.Services, staff);
        var command = Uuid.CreateVersion4();
        var path = $"/v1/system/firm-staff-status-changes/{command}";

        // Act
        using var first = await client.PutAsync(path, Status(staff, false, "Synthetic deactivation", 1), cancellationToken: TestContext.Current.CancellationToken);
        using var later = await client.PutAsync(
            $"/v1/system/firm-staff-status-changes/{Uuid.CreateVersion4()}",
            Status(staff, true, "Synthetic reactivation", 2), cancellationToken: TestContext.Current.CancellationToken);
        using var retried = await client.PutAsync(path, Status(staff, false, "Synthetic deactivation", 1), cancellationToken: TestContext.Current.CancellationToken);
        using var changed = await client.PutAsync(path, Status(staff, false, "Another reason", 1), cancellationToken: TestContext.Current.CancellationToken);
        using var oldRoute = await client.PutAsync($"/v1/system/firm-staff/{staff}/status/{command}",
            Status(staff, false, "Synthetic deactivation", 1), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, later.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), await retried.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var view = JsonDocument.Parse(await retried.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.False(view.RootElement.GetProperty("is_active").GetBoolean());
        Assert.Equal(2, view.RootElement.GetProperty("revision").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, oldRoute.StatusCode);
    }

    [Fact]
    public async Task ShouldExposeRequiredIdentitiesGivenMcpTools()
    {
        // Arrange
        await using var factory = McpFactory();
        using var client = factory.CreateClient();
        await SeedOperatorAsync(factory.Services,
            await McpHostSession.SignInAsync(client, factory.Services, "firm-staff-transport"));
        await using var scenario = await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);
        var staff = Uuid.CreateVersion4();

        // Act
        var tools = await scenario.ListTools(TestContext.Current.CancellationToken);
        var registered = await scenario.When("bdgrz.firm-staff.register", new Dictionary<string, object?>
        {
            ["staff_member_id"] = staff.ToString(),
            ["user_id"] = Uuid.CreateVersion4().ToString(),
            ["practice"] = "attest",
            ["source_reference"] = "Synthetic staff source",
            ["expected_revision"] = 0,
        }, TestContext.Current.CancellationToken).ExpectSuccess();
        var missingCommand = await scenario.When("bdgrz.firm-staff.status.set", new Dictionary<string, object?>
        {
            ["staff_member_id"] = staff.ToString(),
            ["is_active"] = false,
            ["reason"] = "Synthetic",
            ["expected_revision"] = 1,
        }, TestContext.Current.CancellationToken);

        // Assert
        var register = Assert.Single(tools, item => item.Name == "bdgrz.firm-staff.register");
        Assert.Contains("staff_member_id", register.InputSchema.GetProperty("required").EnumerateArray()
            .Select(item => item.GetString()));
        var status = Assert.Single(tools, item => item.Name == "bdgrz.firm-staff.status.set");
        Assert.Contains("command_id", status.InputSchema.GetProperty("required").EnumerateArray()
            .Select(item => item.GetString()));
        Assert.Equal(staff.ToString(), Assert.IsType<JsonElement>(registered.StructuredJson).GetProperty("result")
            .GetProperty("operation_id").GetString());
        Assert.True(missingCommand.IsError);
    }

    static StringContent Body(Uuid user, string practice) => new("{\"user_id\":\"" + user + "\",\"practice\":\"" +
        practice + "\",\"source_reference\":\"Synthetic staff source\",\"expected_revision\":0}", Encoding.UTF8,
        "application/json");

    static StringContent Status(Uuid staff, bool active, string reason, int revision) => new(
        "{\"staff_member_id\":\"" + staff + "\",\"is_active\":" +
        (active ? "true" : "false") + ",\"reason\":\"" + reason + "\",\"expected_revision\":" +
        revision.ToString(CultureInfo.InvariantCulture) + "}", Encoding.UTF8, "application/json");

    static WebApplicationFactory<Program> Factory() => ProviderHttpMcpTests.CreateFactory()
        .WithWebHostBuilder(builder => builder.ConfigureServices(RecognizeEveryUser));

    static WebApplicationFactory<McpProgram> McpFactory() => ProviderHttpMcpTests.CreateMcpFactory()
        .WithWebHostBuilder(builder => builder.ConfigureServices(RecognizeEveryUser));

    static void RecognizeEveryUser(IServiceCollection services)
    {
        services.RemoveAll<IPlatformUserDirectoryReader>();
        services.AddSingleton<IPlatformUserDirectoryReader, ExistingUsers>();
    }

    static async Task LoginAndSeedAsync(WebApplicationFactory<Program> factory, HttpClient client)
    {
        var actor = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "firm-staff-transport@example.com"),
            CultureInfo.InvariantCulture);
        await SeedOperatorAsync(factory.Services, actor);
    }

    static async Task SeedOperatorAsync(IServiceProvider services, Uuid actor)
    {
        await using var scope = services.CreateAsyncScope();
        var operation = Uuid.CreateVersion4();
        var context = new RequestDispatchContext(RequestActor.System);
        Assert.True((await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(
            new PlatformOperator(actor, operation), owner => AggregateOutcome.CommitOnSuccess(owner.GrantBootstrap(
                operation, 0, Uuid.CreateVersion4(), new ActorAttribution("portia:system", "Portia"))), context)).IsSuccess);
    }

    sealed class ExistingUsers : IPlatformUserDirectoryReader
    {
        public ValueTask<bool> ExistsAsync(Uuid userId, CancellationToken ct = default) => ValueTask.FromResult(true);
    }
}

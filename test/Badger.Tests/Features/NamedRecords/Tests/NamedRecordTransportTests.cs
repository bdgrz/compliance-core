using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Host.Mcp;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.NamedRecords.Tests;

/// <summary>
///     The six identified PUT admissions of the named records over HTTP and MCP: every exact retry answers the same
///     frozen 202, a malformed identity is refused before any append, and the old create and revise routes are gone.
/// </summary>
[Trait("Category", "WebIntegration")]
public sealed class NamedRecordTransportTests
{
    [Theory]
    [InlineData("provider", false)]
    [InlineData("provider", true)]
    [InlineData("location", false)]
    [InlineData("location", true)]
    [InlineData("process", false)]
    [InlineData("process", true)]
    public async Task ShouldAcceptRecordAndRevisionWithFrozenResponseGivenExactRetries(string kind, bool mcp)
    {
        // Arrange
        await using var api = mcp ? null : Factory();
        await using var tools = mcp ? McpFactory() : null;
        var services = api?.Services ?? tools!.Services;
        using var client = api?.CreateClient() ?? tools!.CreateClient();
        if (mcp)
            await McpHostSession.SignInAsync(client, services, "named-record-transport");
        else
            await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var owner = await SeedOwnerAsync(services, tenant);
        var (recordId, revisedId, command) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        await SeedAsync(services, kind, tenant, revisedId, owner);
        await using var scenario = mcp ? await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken) : null;

        // Act
        var record = await PutAsync(client, scenario, kind, tenant, recordId, null, owner);
        var recordRetry = await PutAsync(client, scenario, kind, tenant, recordId, null, owner);
        var revise = await PutAsync(client, scenario, kind, tenant, revisedId, command, owner);
        var reviseRetry = await PutAsync(client, scenario, kind, tenant, revisedId, command, owner);

        // Assert
        Assert.Equal(record, recordRetry);
        Assert.Equal(revise, reviseRetry);
        Assert.Equal(recordId.ToString(), JsonElement.Parse(record).GetProperty("operation_id").GetString());
        Assert.Equal(command.ToString(), JsonElement.Parse(revise).GetProperty("operation_id").GetString());
        var accepted = await AcceptedCountAsync(services, kind, tenant, recordId);
        Assert.Equal(1, accepted);
    }

    [Theory]
    [InlineData("providers", "provider-revisions")]
    [InlineData("locations", "location-revisions")]
    [InlineData("operational-processes", "operational-process-revisions")]
    public async Task ShouldRefuseMalformedIdentityAndRetireOldRoutesGivenNamedRecordRoutes(string area, string revisions)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();

        // Act
        using var malformedRecord = await client.ForTenant(tenant).PutAsJsonAsync($"/v1/{area}/not-a-uuid", new { }, cancellationToken: TestContext.Current.CancellationToken);
        using var emptyRecord = await client.ForTenant(tenant).PutAsJsonAsync(
            $"/v1/{area}/00000000-0000-0000-0000-000000000000", new { }, cancellationToken: TestContext.Current.CancellationToken);
        using var malformedRevision = await client.ForTenant(tenant).PutAsJsonAsync(
            $"/v1/{revisions}/not-a-uuid", new { }, cancellationToken: TestContext.Current.CancellationToken);
        using var oldCreate = await client.ForTenant(tenant).PostAsJsonAsync($"/v1/{area}", new { }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, malformedRecord.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, emptyRecord.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformedRevision.StatusCode);
        Assert.True(oldCreate.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
    }

    [Theory]
    [InlineData("bdgrz.provider.record", "provider_id")]
    [InlineData("bdgrz.provider.revise", "command_id")]
    [InlineData("bdgrz.inventory.location.record", "location_id")]
    [InlineData("bdgrz.inventory.location.revise", "command_id")]
    [InlineData("bdgrz.inventory.operational_process.record", "operational_process_id")]
    [InlineData("bdgrz.inventory.operational_process.revise", "command_id")]
    public async Task ShouldRequireTypedIdentityGivenMcpNamedRecordTool(string tool, string identity)
    {
        // Arrange
        await using var factory = McpFactory();
        using var client = factory.CreateClient();
        await McpHostSession.SignInAsync(client, factory.Services, "named-record-transport");
        await using var scenario = await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);

        // Act
        var tools = await scenario.ListTools(TestContext.Current.CancellationToken);

        // Assert
        var listed = Assert.Single(tools, item => item.Name == tool);
        var required = listed.InputSchema.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ToArray();
        Assert.Contains(identity, required);
    }

    static async Task<string> PutAsync(HttpClient client, McpScenario? scenario, string kind, Uuid tenant, Uuid id,
        Uuid? command, Uuid owner)
    {
        var revise = command is not null;
        if (scenario is not null)
        {
            var tool = kind switch
            {
                "provider" => revise ? "bdgrz.provider.revise" : "bdgrz.provider.record",
                "location" => revise ? "bdgrz.inventory.location.revise" : "bdgrz.inventory.location.record",
                _ => revise ? "bdgrz.inventory.operational_process.revise" : "bdgrz.inventory.operational_process.record",
            };
            var arguments = Arguments(kind, tenant, id, command, owner);
            var snapshot = await scenario.When(tool, arguments).ExpectSuccess();
            return Assert.IsType<JsonElement>(snapshot.StructuredJson).GetProperty("result").GetRawText();
        }

        var path = Path(kind, id, command);
        using var body = new StringContent(JsonSerializer.Serialize(Arguments(kind, tenant, id, command, owner)
            .Where(item => item.Key is not ("tenant_id" or "command_id") &&
                (revise || item.Key is not ("provider_id" or "location_id" or "operational_process_id")))
            .ToDictionary(static item => item.Key, static item => item.Value)), Encoding.UTF8, "application/json");
        using var response = await client.ForTenant(tenant).PutAsync(path, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Accepted, text);
        return text;
    }

    static string Path(string kind, Uuid id, Uuid? command)
    {
        var area = kind switch { "provider" => "providers", "location" => "locations", _ => "operational-processes" };
        var revise = kind switch { "provider" => "provider-revisions", "location" => "location-revisions", _ => "operational-process-revisions" };
        return command is null ? $"/v1/{area}/{id}" : $"/v1/{revise}/{command}";
    }

    static Dictionary<string, object?> Arguments(string kind, Uuid tenant, Uuid id, Uuid? command, Uuid owner)
    {
        var revise = command is not null;
        var arguments = new Dictionary<string, object?> { ["tenant_id"] = tenant.ToString() };
        if (revise)
        {
            arguments["command_id"] = command!.Value.ToString();
            arguments["expected_revision"] = 1;
        }

        switch (kind)
        {
            case "provider":
                arguments["provider_id"] = id.ToString();
                arguments["content"] = JsonSerializer.SerializeToElement(
                    new ProviderContent(revise ? "Changed supplier" : "Supplier", "supplier"),
                    ComplianceCoreJsonContext.Default.ProviderContent);
                break;
            case "location":
                arguments["location_id"] = id.ToString();
                arguments["name"] = revise ? "Changed site" : "Site";
                arguments["owner_person_id"] = owner.ToString();
                if (revise)
                    arguments["lifecycle"] = "active";
                else
                    arguments["kind"] = "physical_site";
                break;
            default:
                arguments["operational_process_id"] = id.ToString();
                arguments["name"] = revise ? "Changed process" : "Process";
                arguments["purpose"] = "Purpose";
                arguments["owner_person_id"] = owner.ToString();
                if (revise)
                    arguments["lifecycle"] = "active";
                break;
        }

        return arguments;
    }

    static async Task SeedAsync(IServiceProvider services, string kind, Uuid tenant, Uuid id, Uuid owner)
    {
        switch (kind)
        {
            case "provider":
                await NamedRecordFacts.SeedProviderAsync(services, tenant, id,
                    new ProviderContent("Seeded supplier", "supplier"));
                break;
            case "location":
                await NamedRecordFacts.SeedLocationAsync(services, tenant, id,
                    new LocationContent("physical_site", "Seeded site", null, owner, "active"));
                break;
            default:
                await NamedRecordFacts.SeedProcessAsync(services, tenant, id,
                    new OperationalProcessContent("Seeded process", "Purpose", owner, null, null, "active"));
                break;
        }
    }

    static async Task<Uuid> SeedOwnerAsync(IServiceProvider services, Uuid tenant)
    {
        var owner = Uuid.CreateVersion4();
        await using var scope = services.CreateAsyncScope();
        var rules = new PersonRules(tenant, owner);
        var result = rules.Record("Owner", null, ActorReference.ForMember(Uuid.CreateVersion4(), "Seed"), DateTimeOffset.UtcNow);
        await PersonSeeds.AppendAsync(scope.ServiceProvider, rules);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return owner;
    }

    static async Task<int> AcceptedCountAsync(IServiceProvider services, string kind, Uuid tenant, Uuid id)
    {
        await using var scope = services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var count = kind switch
        {
            "provider" => new NamedRecordsCount((await reader.HydrateAsync(new Provider(tenant, id))).Generation),
            "location" => new NamedRecordsCount((await reader.HydrateAsync(new Location(tenant, id))).Generation),
            _ => new NamedRecordsCount((await reader.HydrateAsync(new OperationalProcess(tenant, id))).Generation),
        };
        return (int)count.Generation;
    }

    static WebApplicationFactory<Program> Factory() => ProviderHttpMcpTests.CreateFactory()
        .WithWebHostBuilder(builder => builder.ConfigureServices(AllowEveryPermission));

    static WebApplicationFactory<McpProgram> McpFactory() => ProviderHttpMcpTests.CreateMcpFactory()
        .WithWebHostBuilder(builder => builder.ConfigureServices(AllowEveryPermission));

    static void AllowEveryPermission(IServiceCollection services)
    {
        services.RemoveAll<IPermissionAuthorizer>();
        services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(true));
    }

    static async Task LoginAsync(HttpClient client)
    {
        using var body = new StringContent("{\"email_address\":\"named-record-transport@example.com\"}", Encoding.UTF8,
            "application/json");
        using var response = await client.PostAsync("/v1/developer-user-sessions", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    sealed record NamedRecordsCount(long Generation);
}

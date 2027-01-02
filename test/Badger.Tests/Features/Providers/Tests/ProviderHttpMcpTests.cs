using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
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
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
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
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Tests;
using Badger.Host.Mcp;
namespace Badger.Tests.Features.Providers.Tests;

[Trait("Category", "WebIntegration")]
public sealed class ProviderHttpMcpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldAcceptRecordAndRevisionWithFrozenResponseGivenAuthorizedHttpOrMcpRetries(bool mcp)
    {
        // Arrange
        await using var api = mcp ? null : CreateFactory();
        await using var tools = mcp ? CreateMcpFactory() : null;
        var services = api?.Services ?? tools!.Services;
        using var client = api?.CreateClient() ?? tools!.CreateClient();
        await SignInAsync(client, services, mcp, "provider-author@example.com");
        var tenantId = Uuid.CreateVersion4();
        var recordedId = Uuid.CreateVersion4();
        var revisedId = Uuid.CreateVersion4();
        var revisionCommand = Uuid.CreateVersion4();
        var content = new ProviderContent("Supplier", "Authored kind", "not_material", [], "No customer data or critical path");
        await NamedRecordFacts.SeedProviderAsync(services, tenantId, revisedId, content with { Name = "Other supplier" });
        await using var scenario = mcp ? await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"),
            TestContext.Current.CancellationToken) : null;

        // Act
        var record = await RecordAsync();
        var recordRetry = await RecordAsync();
        var revise = await ReviseAsync();
        var reviseRetry = await ReviseAsync();
        var recorded = await ProgramManagementServices.HydrateAsync(services, new Provider(tenantId, recordedId));
        var revising = await ProgramManagementServices.HydrateAsync(services, new Provider(tenantId, revisedId));

        // Assert
        Assert.Equal(record, recordRetry);
        Assert.Equal(revise, reviseRetry);
        Assert.Equal(recordedId.ToString(), JsonElement.Parse(record).GetProperty("operation_id").GetString());
        Assert.Equal(revisionCommand.ToString(), JsonElement.Parse(revise).GetProperty("operation_id").GetString());
        Assert.Equal(1L, recorded.Generation);
        Assert.Equal(0L, recorded.Revision);
        Assert.Equal(2L, revising.Generation);
        Assert.Equal(1L, revising.Revision);
        Assert.Equal(revisionCommand, revising.Pending!.RootOperationId);

        async Task<string> RecordAsync()
        {
            if (scenario is not null)
                return Result(await scenario.When("bdgrz.provider.record", new Dictionary<string, object?>
                {
                    ["provider_id"] = recordedId.ToString(),
                    ["tenant_id"] = tenantId.ToString(),
                    ["content"] = JsonSerializer.SerializeToElement(content, ComplianceCoreJsonContext.Default.ProviderContent),
                }).ExpectSuccess()).GetRawText();
            using var body = Body(content);
            using var response = await client.ForTenant(tenantId).PutAsync($"/v1/providers/{recordedId}", body);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.Accepted, text);
            return text;
        }

        async Task<string> ReviseAsync()
        {
            var changed = content with { Name = "Changed supplier" };
            if (scenario is not null)
                return Result(await scenario.When("bdgrz.provider.revise", new Dictionary<string, object?>
                {
                    ["command_id"] = revisionCommand.ToString(),
                    ["tenant_id"] = tenantId.ToString(),
                    ["provider_id"] = revisedId.ToString(),
                    ["expected_revision"] = 1,
                    ["content"] = JsonSerializer.SerializeToElement(changed, ComplianceCoreJsonContext.Default.ProviderContent),
                }).ExpectSuccess()).GetRawText();
            using var body = new StringContent("{\"provider_id\":\"" + revisedId + "\",\"expected_revision\":1,\"content\":" + JsonSerializer.Serialize(changed,
                ComplianceCoreJsonContext.Default.ProviderContent) + "}", Encoding.UTF8, "application/json");
            using var response = await client.ForTenant(tenantId).PutAsync($"/v1/provider-revisions/{revisionCommand}", body);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.Accepted, text);
            return text;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReadEmptyTenantRegisterGivenAuthorizedHttpOrMcpCaller(bool mcp)
    {
        // Arrange
        await using var api = mcp ? null : CreateFactory();
        await using var tools = mcp ? CreateMcpFactory() : null;
        var services = api?.Services ?? tools!.Services;
        using var client = api?.CreateClient() ?? tools!.CreateClient();
        await SignInAsync(client, services, mcp, "provider-reader@example.com");
        var tenantId = Uuid.CreateVersion4();
        await using var scenario = mcp ? await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"),
            TestContext.Current.CancellationToken) : null;

        // Act
        JsonElement page;
        if (scenario is not null)
        {
            var listed = await scenario.When("bdgrz.providers.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId.ToString(),
                ["limit"] = 1,
            }, TestContext.Current.CancellationToken).ExpectSuccess();
            page = Result(listed);
        }
        else
        {
            using var listed = await client.ForTenant(tenantId).GetAsync("/v1/providers?limit=1", cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
            using var json = JsonDocument.Parse(await listed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            page = json.RootElement.Clone();
        }

        // Assert
        Assert.Equal(0, page.GetProperty("items").GetArrayLength());
    }

    static async Task SignInAsync(HttpClient client, IServiceProvider services, bool mcp, string subject)
    {
        if (mcp)
        {
            await McpHostSession.SignInAsync(client, services, subject);
            return;
        }
        using var login = await client.PostAsJsonAsync("/v1/developer-user-sessions", new Login(subject), CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    static JsonElement Result(McpCallSnapshot snapshot) => Assert.IsType<JsonElement>(snapshot.StructuredJson).GetProperty("result");

    static StringContent Body(ProviderContent content) => new("{\"content\":" + JsonSerializer.Serialize(content,
        ComplianceCoreJsonContext.Default.ProviderContent) + "}", Encoding.UTF8, "application/json");

    internal static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(Configure);

    /// <summary>The separate MCP host on the same in-memory substitutes.</summary>
    internal static WebApplicationFactory<McpProgram> CreateMcpFactory() =>
        new WebApplicationFactory<McpProgram>().WithWebHostBuilder(Configure);

    static void Configure(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
        builder.UseSetting("BDGRZ_SESSION_SIGNING_KEY", "bdgrz-test-session-signing-key-000001");
        builder.UseSetting("Cassie:ConnectionString", "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=test");
        builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
        builder.UseSetting("Fitz:ApplicationName", "provider-register-tests");
        builder.ConfigureServices(services =>
        {
            InMemoryWebHost.RemoveInfrastructure(services);
            var store = new InMemoryEventStore();
            services.RemoveAll<IEventStore>();
            services.RemoveAll<IDomainEventReader>();
            services.AddSingleton<IEventStore>(store);
            services.AddSingleton<IDomainEventReader>(store);
            services.RemoveAll<IKvClient>();
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.RemoveAll<ISourceFactResolver>();
            services.AddScoped<ISourceFactResolver>(provider =>
                new EventStoreSourceFactResolver(provider.GetRequiredService<IDomainEventReader>()));
            services.RemoveAll<ITenantMembershipDirectoryReader>();
            services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(true));
            services.RemoveAll<ITenantActivity>();
            services.AddSingleton<ITenantActivity, ActiveTenant>();
            services.RemoveAll<IAccessGrantPermissionAuthorizer>();
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(new RecordingPermissionAuthorizer(true)));
        });
    }

    sealed record Login([property: JsonPropertyName("email_address")] string EmailAddress);
}

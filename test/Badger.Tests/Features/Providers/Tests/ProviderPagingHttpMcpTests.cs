using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Authentication;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Events;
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
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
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
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.Providers.Tests;

public sealed class ProviderPagingHttpMcpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldExhaustScopedCurrentAndHistoryPagesGivenTwoTenantsAndHttpOrMcp(bool mcp)
    {
        // Arrange
        await using var api = mcp ? null : ProviderHttpMcpTests.CreateFactory();
        await using var tools = mcp ? ProviderHttpMcpTests.CreateMcpFactory() : null;
        var services = api?.Services ?? tools!.Services;
        using var client = api?.CreateClient() ?? tools!.CreateClient();
        await SignInAsync(client, services, mcp);
        Uuid[] tenants = [Uuid.CreateVersion4(), Uuid.CreateVersion4()];
        var identities = new Dictionary<Uuid, List<Uuid>>();
        foreach (var tenant in tenants)
        {
            identities[tenant] = [];
            for (var index = 0; index < 2; index++)
            {
                var providerId = Uuid.CreateVersion4();
                await NamedRecordFacts.SeedProviderAsync(services, tenant, providerId,
                    new ProviderContent($"Tenant {tenant} provider {index}", "supplier"));
                await NamedRecordFacts.SeedProviderAsync(services, tenant, providerId,
                    new ProviderContent($"Revised {tenant} provider {index}", "supplier"));
                identities[tenant].Add(providerId);
            }
            await CatchUpAsync(services, tenant);
        }
        await using var scenario = mcp ? await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"),
            TestContext.Current.CancellationToken) : null;

        // Act
        foreach (var tenant in tenants)
        {
            var otherTenant = tenants.Single(item => item != tenant);
            var first = await ReadPageAsync(client, scenario, tenant, null, null);
            var next = first.GetProperty("nextCursor").GetString();
            Assert.NotNull(next);
            var second = await ReadPageAsync(client, scenario, tenant, null, next);
            Assert.False(second.TryGetProperty("nextCursor", out _));
            var current = first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray()).ToArray();
            Assert.Equal(2, current.Length);
            Assert.Equal(identities[tenant].Order(), current.Select(item => Uuid.Parse(item.GetProperty("provider_id").GetString()!, null)).Order());
            Assert.All(current, item =>
            {
                Assert.Equal(2, item.GetProperty("revision").GetInt64());
                Assert.Equal(tenant.ToString(), item.GetProperty("tenant_id").GetString());
                Assert.StartsWith($"Revised {tenant} provider ", item.GetProperty("content").GetProperty("name").GetString());
            });
            await ExpectCursorDeniedAsync(client, scenario, otherTenant, null, next);
            foreach (var provider in identities[tenant])
            {
                var firstHistory = await ReadPageAsync(client, scenario, tenant, provider, null);
                var historyCursor = firstHistory.GetProperty("nextCursor").GetString();
                Assert.NotNull(historyCursor);
                var secondHistory = await ReadPageAsync(client, scenario, tenant, provider, historyCursor);
                var history = firstHistory.GetProperty("items").EnumerateArray().Concat(secondHistory.GetProperty("items").EnumerateArray()).OrderBy(item => item.GetProperty("revision").GetInt64()).ToArray();
                Assert.False(secondHistory.TryGetProperty("nextCursor", out _));
                Assert.Equal(new long[] { 1, 2 }, history.Select(item => item.GetProperty("revision").GetInt64()));
                Assert.StartsWith($"Tenant {tenant} provider ", history[0].GetProperty("content").GetProperty("name").GetString());
                Assert.StartsWith($"Revised {tenant} provider ", history[1].GetProperty("content").GetProperty("name").GetString());
                Assert.All(history, item => Assert.Equal(provider.ToString(), item.GetProperty("provider_id").GetString()));
                var otherProvider = identities[tenant].Single(item => item != provider);
                await ExpectCursorDeniedAsync(client, scenario, tenant, otherProvider, historyCursor);
                await ExpectCursorDeniedAsync(client, scenario, tenant, provider, next);
            }
        }

        // Assert
        Assert.Equal(4, identities.Values.Sum(items => items.Count));
    }

    /// <summary>The MCP host issues no session of its own, so its client carries one for a registered identity.</summary>
    static async Task SignInAsync(HttpClient client, IServiceProvider services, bool mcp)
    {
        if (!mcp)
        {
            using var login = await client.PostAsJsonAsync("/v1/developer-user-sessions", new { email_address = "provider-pages@example.com" });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            return;
        }
        var user = Uuid.CreateVersion4();
        var identity = new UserIdentity("test", "provider-pages");
        await services.GetRequiredService<IEventStore>().AppendAsync(identity.Stream, 0,
            [DomainEventSeed.Attach(new UserIdentityRegistered(user, "test", "provider-pages", null), identity.Id, 1)]);
        var token = services.GetRequiredService<BdgrzSessionTokens>().Issue(identity.Id, user, null, DateTimeOffset.UtcNow);
        client.DefaultRequestHeaders.Add("Cookie", $"bdgrz_session={token}");
    }

    static Dictionary<string, object?> Arguments(Uuid tenant, Uuid? provider, string? cursor)
    {
        var arguments = new Dictionary<string, object?> { ["tenant_id"] = tenant.ToString(), ["limit"] = 1 };
        if (provider is not null)
            arguments["provider_id"] = provider.ToString();
        if (cursor is not null)
            arguments["cursor"] = cursor;
        return arguments;
    }

    static string ListPath(Uuid? provider, string? cursor) => "/v1/providers" +
        (provider is null ? "" : $"/{provider}/revisions") + "?limit=1" + (cursor is null ? "" : "&cursor=" + Uri.EscapeDataString(cursor));

    static async Task<HttpResponseMessage> GetPageAsync(HttpClient client, Uuid tenant, Uuid? provider, string? cursor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ListPath(provider, cursor));
        request.Headers.Add("Tenant-Id", tenant.ToString());
        return await client.SendAsync(request);
    }

    static async Task<JsonElement> ReadPageAsync(HttpClient client, McpScenario? scenario, Uuid tenant, Uuid? provider, string? cursor)
    {
        if (scenario is not null)
        {
            var snapshot = await scenario.When(provider is null ? "bdgrz.providers.list" : "bdgrz.provider.revisions.list", Arguments(tenant, provider, cursor)).ExpectSuccess();
            return Assert.IsType<JsonElement>(snapshot.StructuredJson).GetProperty("result");
        }
        using var response = await GetPageAsync(client, tenant, provider, cursor);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    static async Task ExpectCursorDeniedAsync(HttpClient client, McpScenario? scenario, Uuid tenant, Uuid? provider, string cursor)
    {
        if (scenario is not null)
        {
            await scenario.When(provider is null ? "bdgrz.providers.list" : "bdgrz.provider.revisions.list", Arguments(tenant, provider, cursor)).ExpectFailure("Validation");
            return;
        }
        using var response = await GetPageAsync(client, tenant, provider, cursor);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    static Task CatchUpAsync(IServiceProvider provider, Uuid tenant) =>
        ProviderProjectionHelper.CatchUpAsync(provider, tenant);
}

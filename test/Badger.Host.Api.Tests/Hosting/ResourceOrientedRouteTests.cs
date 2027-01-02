using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Badger.Host.Api.Tests.Hosting;

/// <summary>Holds the mapped API to ADR 0011: paths name resources, and the HTTP method carries the action.</summary>
public sealed class ResourceOrientedRouteTests
{
    static readonly string[] Actions =
    [
        "abandon", "accept", "add", "amend", "approve", "assign", "cancel", "change", "close", "configure", "correct",
        "create", "deliver", "delete", "disable", "discard", "enable", "end", "evaluate", "freeze", "generate", "get",
        "link", "list", "logout", "mark", "propose", "record", "register", "remove", "reopen", "resolve", "retire",
        "review", "revise", "revoke", "set", "start", "submit", "update", "withdraw",
    ];

    /// <summary>Routes still to be migrated. Remove each entry with its route; never add one.</summary>
    static readonly string[] Pending =
    [
        "/auth/logout",
        "/v1/examinations/{examination_id}/type-i-baselines/{baseline_id}/freeze",
        "/v1/service-identities/{service_identity_id}/disable",
        "/v1/service-identities/{service_identity_id}/enable",
        "/v1/service-identities/{service_identity_id}/owner/change",
        "/v1/service-identities/{service_identity_id}/purpose/change",
        "/v1/service-identities/{service_identity_id}/retire",
        "/v1/service-identities/{service_identity_id}/review",
        "/v1/waivers/{waiver_id}/review",
        "/v1/waivers/{waiver_id}/revoke",
        "/v1/work-relationships/{relationship_id}/end",
        "/v1/work-relationships/{relationship_id}/leave/end",
        "/v1/work-relationships/{relationship_id}/leave/start",
        "/v1/work-relationships/{relationship_id}/start",
    ];

    [Fact]
    public async Task ShouldNameResourcesInsteadOfActionsGivenMappedRoutes()
    {
        // Arrange
        await using var factory = Factory();

        // Act
        var violations = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => "/" + endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Where(path => path.Split('/').Any(IsAction))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);

        // Assert
        Assert.Equal(Pending.Order(StringComparer.Ordinal), violations);
    }

    // "close-preview" and "change-previews" name things; "revise-provider" and a bare "close" name actions.
    static bool IsAction(string segment) => Actions.Contains(segment) ||
        segment.Split('-') is [var first, .., var last] && Actions.Contains(first) &&
        !(first is "change" or "close" or "review") && last.Length > 0;

    static WebApplicationFactory<Program> Factory() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
        builder.UseSetting("Cassie:ConnectionString",
            "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=test");
        builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
        builder.UseSetting("Fitz:ApplicationName", "compliance-route-tests");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IHostedService>();
            var store = new InMemoryEventStore();
            services.RemoveAll<IEventStore>();
            services.RemoveAll<IDomainEventReader>();
            services.AddSingleton<IEventStore>(store);
            services.AddSingleton<IDomainEventReader>(store);
            services.RemoveAll<IKvClient>();
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
        });
    });
}

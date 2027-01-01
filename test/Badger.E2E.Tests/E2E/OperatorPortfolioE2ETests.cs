using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class OperatorPortfolioE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldListPlatformTenantMetadataGivenConfiguredOperatorAndHostMode(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-operator-portfolio-{Guid.NewGuid():N}";
        // Both theory cases share the class broker and platform operator streams.
        const string operatorEmail = "operator-portfolio-e2e@example.com";
        const string ordinaryEmail = "ordinary-portfolio-e2e@example.com";
        IHost? worker = null;
        if (splitHosts)
        {
            var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                EnvironmentName = "Development",
            });
            builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
            builder.Configuration["Fitz:ApplicationName"] = applicationName;
            builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
            builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
            worker = builder.Build();
            await worker.StartAsync(TestContext.Current.CancellationToken);
        }

        try
        {
            Uuid operatorId;
            Uuid suspendedTenantId;
            Uuid activeTenantId;
            await using (var seedFactory = E2EAppFactory.Create(broker, applicationName))
            {
                using var seedClient = CreateClient(seedFactory, splitHosts);
                operatorId = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(seedClient,
                    operatorEmail), CultureInfo.InvariantCulture);
                suspendedTenantId = await RegisterAsync(seedClient, "Suspended");
                using var ordinarySeedClient = CreateClient(seedFactory, splitHosts);
                await TenantInvitationTestSupport.LoginAsync(ordinarySeedClient, ordinaryEmail);
                activeTenantId = await RegisterAsync(ordinarySeedClient, "Active");
                await WaitForActiveAsync(seedClient, suspendedTenantId);
                using var suspended = await seedClient.PostAsync(
                    $"/api/v1/tenants/{suspendedTenantId}/suspensions", null, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NoContent, suspended.StatusCode);
            }

            await using var factory = E2EAppFactory.Create(broker, applicationName)
                .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                    services.AddSingleton(new PlatformOperatorAuthority([operatorId]))));
            using var operatorClient = CreateClient(factory, splitHosts);
            using var ordinaryClient = CreateClient(factory, splitHosts);
            Assert.Equal(operatorId, Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(
                operatorClient, operatorEmail), CultureInfo.InvariantCulture));
            var ordinaryId = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(
                ordinaryClient, ordinaryEmail), CultureInfo.InvariantCulture);
            if (worker is not null)
            {
                await using var scope = worker.Services.CreateAsyncScope();
                var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
                var seeded = false;
                var seedDeadline = DateTimeOffset.UtcNow.AddSeconds(15);
                while (DateTimeOffset.UtcNow < seedDeadline)
                {
                    var owner = await reader.HydrateAsync(new PlatformOperator(operatorId), Xunit.TestContext.Current.CancellationToken);
                    if (owner.IsActive)
                    {
                        seeded = true;
                        break;
                    }
                    await Task.Delay(100, TestContext.Current.CancellationToken);
                }
                if (!seeded)
                {
                    await using var apiScope = factory.Services.CreateAsyncScope();
                    var apiOwner = await apiScope.ServiceProvider.GetRequiredService<IAggregateReader>()
                        .HydrateAsync(new PlatformOperator(operatorId), TestContext.Current.CancellationToken);
                    Assert.Fail($"The worker did not read the operator bootstrap; API operator active={apiOwner.IsActive}.");
                }
            }
            const string path = "/api/v1/platform/tenants";

            // Act
            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            var observed = new Dictionary<Uuid, string>();
            while (DateTimeOffset.UtcNow < deadline)
            {
                observed = await ReadAllAsync(operatorClient, path);
                if (observed.GetValueOrDefault(suspendedTenantId) == "suspended" &&
                    observed.GetValueOrDefault(activeTenantId) == "active")
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }

            // Assert
            Assert.True(observed.GetValueOrDefault(suspendedTenantId) == "suspended",
                $"Expected suspended tenant {suspendedTenantId}; observed {string.Join(", ", observed)}");
            Assert.True(observed.GetValueOrDefault(activeTenantId) == "active",
                $"Expected active tenant {activeTenantId}; observed {string.Join(", ", observed)}");
            using var firstPage = await operatorClient.GetAsync($"{path}?limit=1", Xunit.TestContext.Current.CancellationToken);
            using var firstDocument = JsonDocument.Parse(await firstPage.Content.ReadAsStreamAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken));
            var cursor = firstDocument.RootElement.GetProperty("next_cursor").GetString();
            Assert.NotNull(cursor);
            Assert.Single(firstDocument.RootElement.GetProperty("items").EnumerateArray());
            using var secondPage = await operatorClient.GetAsync(
                $"{path}?limit=1&cursor={Uri.EscapeDataString(cursor)}", Xunit.TestContext.Current.CancellationToken);
            using var secondDocument = JsonDocument.Parse(await secondPage.Content.ReadAsStreamAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken));
            Assert.Single(secondDocument.RootElement.GetProperty("items").EnumerateArray());
            Assert.NotEqual(
                firstDocument.RootElement.GetProperty("items")[0].GetProperty("tenant_id").GetString(),
                secondDocument.RootElement.GetProperty("items")[0].GetProperty("tenant_id").GetString());

            foreach (var query in new[] { "?limit=0", "?limit=201", "?cursor=not-a-cursor" })
            {
                using var invalid = await operatorClient.GetAsync($"{path}{query}", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            }

            using var denied = await ordinaryClient.GetAsync(path, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            using var unauthenticated = factory.CreateClient();
            using var unauthorized = await unauthenticated.GetAsync(path, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
            using var noClientRecordAccess = await operatorClient.GetAsync(
                $"/api/v1/tenants/{activeTenantId}/programs", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, noClientRecordAccess.StatusCode);

            await using var operatorMcp = await McpScenario.ConnectAsync(operatorClient,
                new Uri(operatorClient.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
            _ = await operatorMcp.When("bdgrz.platform.tenant.list",
                new Dictionary<string, object?> { ["limit"] = 2 }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            foreach (var invalidInput in new[]
                     {
                         new Dictionary<string, object?> { ["limit"] = 0 },
                         new Dictionary<string, object?> { ["limit"] = 201 },
                         new Dictionary<string, object?> { ["cursor"] = "not-a-cursor" },
                     })
                _ = await operatorMcp.When("bdgrz.platform.tenant.list", invalidInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectFailure("Validation");
            await using var ordinaryMcp = await McpScenario.ConnectAsync(ordinaryClient,
                new Uri(ordinaryClient.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
            _ = await ordinaryMcp.When("bdgrz.platform.tenant.list",
                new Dictionary<string, object?>(), Xunit.TestContext.Current.CancellationToken).ExpectFailure();

            var initialOperator = await ReadOperatorStateAsync(operatorClient, operatorId);
            var initialOrdinary = await ReadOperatorStateAsync(operatorClient, ordinaryId);
            using var deniedGrant = await ordinaryClient.PutAsJsonAsync($"/api/v1/platform/operator-grants/{Guid.NewGuid()}", new
            {
                user_id = operatorId.ToString(),
                reason = "Attempt without platform access",
                expected_revision = initialOperator.GetProperty("operator_revision").GetUInt64(),
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, deniedGrant.StatusCode);
            _ = await ordinaryMcp.When("bdgrz.platform.operator.list",
                new Dictionary<string, object?>(), Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            using var unknownUserGrant = await operatorClient.PutAsJsonAsync($"/api/v1/platform/operator-grants/{Guid.NewGuid()}", new
            {
                user_id = Uuid.CreateVersion4().ToString(),
                reason = "Unknown user cannot receive access",
                expected_revision = 0,
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, unknownUserGrant.StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<IPlatformUserDirectoryReader>();
                var userDeadline = DateTimeOffset.UtcNow.AddSeconds(15);
                while (DateTimeOffset.UtcNow < userDeadline && !await users.ExistsAsync(ordinaryId,
                    ct: Xunit.TestContext.Current.CancellationToken))
                    await Task.Delay(100, TestContext.Current.CancellationToken);
                Assert.True(await users.ExistsAsync(ordinaryId, ct: Xunit.TestContext.Current.CancellationToken));
            }

            _ = await operatorMcp.When("bdgrz.platform.operator.grant",
                new Dictionary<string, object?>
                {
                    ["user_id"] = ordinaryId.ToString(),
                    ["reason"] = "Rotate platform operations",
                    ["command_id"] = Guid.NewGuid().ToString(),
                    ["expected_revision"] = initialOrdinary.GetProperty("operator_revision").GetUInt64(),
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            if (worker is not null)
            {
                await using var scope = worker.Services.CreateAsyncScope();
                var owner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
                    .HydrateAsync(new PlatformOperator(ordinaryId), TestContext.Current.CancellationToken);
                Assert.True(owner.IsActive);
            }
            _ = await ordinaryMcp.When("bdgrz.platform.operator.list",
                new Dictionary<string, object?>(), Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

            // Establish a confirmed replacement before releasing the original primary.
            var current = await ReadOperatorStateAsync(ordinaryClient, ordinaryId);
            await RetryPrimaryAsync(ordinaryClient,
                $"/api/v1/platform/operators/{ordinaryId}/primary-designations/{Guid.NewGuid()}",
                new { expected_revision = current.GetProperty("primary_revision").GetUInt64() });
            current = await ReadOperatorStateAsync(ordinaryClient, operatorId);
            await RetryPrimaryAsync(ordinaryClient,
                $"/api/v1/platform/operators/{operatorId}/primary-releases/{Guid.NewGuid()}",
                new
                {
                    generation = current.GetProperty("seat_generation").GetUInt64(),
                    expected_revision = current.GetProperty("primary_revision").GetUInt64(),
                    reason = "Transfer platform operations"
                });
            current = await ReadOperatorStateAsync(ordinaryClient, operatorId);
            _ = await ordinaryMcp.When("bdgrz.platform.operator.revoke",
                new Dictionary<string, object?>
                {
                    ["user_id"] = operatorId.ToString(),
                    ["reason"] = "Transfer platform operations",
                    ["command_id"] = Guid.NewGuid().ToString(),
                    ["expected_revision"] = current.GetProperty("operator_revision").GetUInt64(),
                    ["assignment_id"] = current.GetProperty("grant_episode_id").GetString(),
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            using var revokedAccess = await operatorClient.GetAsync("/api/v1/platform/operators", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, revokedAccess.StatusCode);
            _ = await operatorMcp.When("bdgrz.platform.operator.list",
                new Dictionary<string, object?>(), Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            var sole = await ReadOperatorStateAsync(ordinaryClient, ordinaryId);
            using var lastOperator = await ordinaryClient.PutAsJsonAsync($"/api/v1/platform/operator-revocations/{Guid.NewGuid()}", new
            {
                user_id = ordinaryId.ToString(),
                reason = "Would leave no primary",
                expected_revision = sole.GetProperty("operator_revision").GetUInt64(),
                assignment_id = sole.GetProperty("grant_episode_id").GetString(),
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, lastOperator.StatusCode);

            await using var restartedApi = E2EAppFactory.Create(broker, applicationName)
                .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                    services.AddSingleton(new PlatformOperatorAuthority([operatorId]))));
            using var restartedOperator = CreateClient(restartedApi, splitHosts);
            await TenantInvitationTestSupport.LoginAsync(restartedOperator, operatorEmail);
            using var stillRevoked = await restartedOperator.GetAsync("/api/v1/platform/operators", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, stillRevoked.StatusCode);

            current = await ReadOperatorStateAsync(ordinaryClient, operatorId);
            _ = await ordinaryMcp.When("bdgrz.platform.operator.grant",
                new Dictionary<string, object?>
                {
                    ["user_id"] = operatorId.ToString(),
                    ["reason"] = "Complete operator rotation test",
                    ["command_id"] = Guid.NewGuid().ToString(),
                    ["expected_revision"] = current.GetProperty("operator_revision").GetUInt64(),
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            current = await ReadOperatorStateAsync(ordinaryClient, operatorId);
            await RetryPrimaryAsync(ordinaryClient,
                $"/api/v1/platform/operators/{operatorId}/primary-designations/{Guid.NewGuid()}",
                new { expected_revision = current.GetProperty("primary_revision").GetUInt64() });
            current = await ReadOperatorStateAsync(operatorClient, ordinaryId);
            await RetryPrimaryAsync(operatorClient,
                $"/api/v1/platform/operators/{ordinaryId}/primary-releases/{Guid.NewGuid()}",
                new
                {
                    generation = current.GetProperty("seat_generation").GetUInt64(),
                    expected_revision = current.GetProperty("primary_revision").GetUInt64(),
                    reason = "Restore initial primary"
                });
            current = await ReadOperatorStateAsync(operatorClient, ordinaryId);
            _ = await operatorMcp.When("bdgrz.platform.operator.revoke",
                new Dictionary<string, object?>
                {
                    ["user_id"] = ordinaryId.ToString(),
                    ["reason"] = "Restore initial operator for the next host mode",
                    ["command_id"] = Guid.NewGuid().ToString(),
                    ["expected_revision"] = current.GetProperty("operator_revision").GetUInt64(),
                    ["assignment_id"] = current.GetProperty("grant_episode_id").GetString(),
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        finally
        {
            if (worker is not null)
            {
                await worker.StopAsync(TestContext.Current.CancellationToken);
                worker.Dispose();
            }
        }
    }

    static async Task<JsonElement> ReadOperatorStateAsync(HttpClient client, Uuid userId)
    {
        using var response = await client.GetAsync($"/api/v1/platform/operators/{userId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        return document.RootElement.Clone();
    }

    static async Task RetryPrimaryAsync<T>(HttpClient client, string path, T request)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.PutAsJsonAsync(path, request);
            if (response.IsSuccessStatusCode)
                return;
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(100);
        }
        Assert.Fail($"Primary transition did not settle: {path}");
    }

    static HttpClient CreateClient(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        bool splitHosts)
    {
        var priorMode = TestHostMode.Current;
        try
        {
            if (splitHosts)
                TestHostMode.Set("api");
            return factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(priorMode);
        }
    }

    static async Task<Uuid> RegisterAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/tenants", new
        {
            name,
            slug = $"portfolio-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        return Uuid.Parse(document.RootElement.GetProperty("tenant_id").GetString()!,
            CultureInfo.InvariantCulture);
    }

    static async Task WaitForActiveAsync(HttpClient client, Uuid tenantId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/api/v1/tenants/{tenantId}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
                if (document.RootElement.GetProperty("status").GetString() == "active")
                    return;
            }
            await Task.Delay(250);
        }
        Assert.Fail("The tenant did not become active before suspension.");
    }

    static async Task<Dictionary<Uuid, string>> ReadAllAsync(HttpClient client, string path)
    {
        var observed = new Dictionary<Uuid, string>();
        string? cursor = null;
        do
        {
            var query = $"{path}?limit=2";
            if (cursor is not null)
                query += $"&cursor={Uri.EscapeDataString(cursor)}";
            using var response = await client.GetAsync(query);
            Assert.True(response.StatusCode == HttpStatusCode.OK,
                $"Portfolio returned {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
            foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
                observed[Uuid.Parse(item.GetProperty("tenant_id").GetString()!, CultureInfo.InvariantCulture)] =
                    item.GetProperty("status").GetString()!;
            cursor = document.RootElement.GetProperty("next_cursor").GetString();
        } while (cursor is not null);
        return observed;
    }
}

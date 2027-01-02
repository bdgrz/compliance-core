using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Badger;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ProviderAssuranceE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRetainReportsAndPersonalReviewsGivenStandaloneOrSplitHostAndWorkerRestart(bool split)
    {
        // Arrange
        var applicationName = $"compliance-assurance-{Guid.NewGuid():N}";
        using var worker = split ? BuildWorker(applicationName) : null;
        if (worker is not null)
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        var previousMode = TestHostMode.Current;
        HttpClient client;
        try
        {
            TestHostMode.Set(split ? "api" : "in-process");
            client = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(previousMode);
        }
        using var owner = client;
        await TenantInvitationTestSupport.LoginAsync(owner, $"assurance-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var providerId = await RecordProviderAsync(owner, tenantId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var periodEnd = today.AddDays(-60);

        // Act
        var reportId = Guid.NewGuid();
        using var recorded = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/providers/{providerId}/assurance-reports/{reportId}", new { content = Report(periodEnd, "Example Assurance LLP") }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        Assert.Equal(reportId, (await recorded.Content.ReadFromJsonAsync<ReportRegistration>(cancellationToken: Xunit.TestContext.Current.CancellationToken))!.ReportId);
        using var review = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/providers/{providerId}/reviews/{Guid.NewGuid()}", new
        {
            content = new
            {
                reviewed_at = Iso(today.AddDays(-30)),
                next_review_due = Iso(today.AddDays(300)),
                evidence_kind = "soc2_type2",
                conclusion = "acceptable",
                rationale = "Reviewed against our controls.",
                assurance_report_id = reportId,
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, review.StatusCode);
        await WaitForListAsync(owner.ForTenant(tenantId), $"/v1/providers/{providerId}/assurance-reports", 1);
        await WaitForListAsync(owner.ForTenant(tenantId), $"/v1/providers/{providerId}/reviews", 1);
        if (worker is not null)
            await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        using var revised = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/assurance-report-revisions/{Guid.NewGuid()}", new
        {
            provider_id = providerId,
            report_id = reportId,
            expected_revision = 1,
            content = Report(periodEnd, "Renamed Assurance LLP"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        if (split)
        {
            using var lagging = await owner.ForTenant(tenantId).GetAsync($"/v1/providers/{providerId}/assurance-reports", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, lagging.StatusCode);
            Assert.Equal("true", lagging.Headers.GetValues("Portia-Transient").Single());
        }
        using var restartedWorker = split ? BuildWorker(applicationName) : null;
        if (restartedWorker is not null)
            await restartedWorker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        var issuer = await WaitForIssuerAsync(owner.ForTenant(tenantId), $"/v1/providers/{providerId}/assurance-reports", "Renamed Assurance LLP");

        // Assert
        Assert.Equal("Renamed Assurance LLP", issuer);
        using var coverageResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/providers/{providerId}/assurance-coverage", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, coverageResponse.StatusCode);
        var coverage = await coverageResponse.Content.ReadFromJsonAsync<CoverageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("current", coverage!.Status);
        Assert.False(coverage.Complete);
        Assert.Contains("uncovered_after_period", coverage.Reasons);
        await using var mcp = await McpScenario.ConnectAsync(owner, new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        var mcpReviews = await mcp.When("bdgrz.provider.reviews.list", new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId,
            ["provider_id"] = providerId,
        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        Assert.Equal(1, Assert.IsType<JsonElement>(mcpReviews.StructuredJson).GetProperty("result").GetProperty("items").GetArrayLength());
        var otherTenantId = await CreateTenantAsync(owner);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, otherTenantId);
        var otherProviderId = await RecordProviderAsync(owner, otherTenantId);
        using var foreignReports = await owner.ForTenant(otherTenantId).GetAsync($"/v1/providers/{providerId}/assurance-reports", Xunit.TestContext.Current.CancellationToken);
        using var foreignCoverage = await owner.ForTenant(otherTenantId).GetAsync($"/v1/providers/{providerId}/assurance-coverage", Xunit.TestContext.Current.CancellationToken);
        using var otherCoverage = await owner.ForTenant(otherTenantId).GetAsync($"/v1/providers/{otherProviderId}/assurance-coverage", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, foreignReports.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignCoverage.StatusCode);
        Assert.Equal("no_review", (await otherCoverage.Content.ReadFromJsonAsync<CoverageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken))!.Status);
        if (restartedWorker is not null)
            await restartedWorker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
    }

    IHost BuildWorker(string applicationName)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        return builder.Build();
    }

    static object Report(DateOnly periodEnd, string issuer) => new
    {
        report_kind = "soc2_type2",
        issuer,
        scope = "Hosting platform",
        period_start = Iso(periodEnd.AddDays(-364)),
        period_end = Iso(periodEnd),
        opinion = "unqualified",
        opinion_source = "Independent service auditor's report, section I",
        citation = new
        {
            artifact_kind = "soc2_report",
            title = "Annual SOC 2 Type 2",
            version_or_date = Iso(periodEnd),
            locator = "report.pdf page 4",
            metadata_classification = "restricted",
        },
    };

    static readonly string[] CustomerData = ["customer_data"];

    static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static async Task<Guid> CreateTenantAsync(HttpClient client)
    {
        using var response = await client.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Assurance tenant",
            slug = $"assurance-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TenantDocument>())!.TenantId;
    }

    static async Task<Guid> RecordProviderAsync(HttpClient client, Guid tenantId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var providerId = Guid.NewGuid();
            using var response = await client.ForTenant(tenantId).PutAsJsonAsync($"/v1/providers/{providerId}", new
            {
                content = new
                {
                    name = "Hosting supplier",
                    provider_kind = "vendor",
                    materiality = "material",
                    materiality_basis = CustomerData,
                    materiality_rationale = "Processes customer data",
                },
            });
            if (response.StatusCode == HttpStatusCode.Accepted)
                return providerId;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("The explicit organization provider management grant was not projected.");
    }

    static async Task WaitForListAsync(TenantHttpClient client, string path, int count)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if (json.RootElement.GetProperty("items").GetArrayLength() == count)
                    return;
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"{path} was not projected.");
    }

    static async Task<string> WaitForIssuerAsync(TenantHttpClient client, string path, string issuer)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var current = json.RootElement.GetProperty("items")[0].GetProperty("content").GetProperty("issuer").GetString()!;
                if (current == issuer)
                    return current;
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"{path} did not reach the revised report.");
    }

    sealed record TenantDocument([property: JsonPropertyName("tenant_id")] Guid TenantId);
    sealed record ProviderRegistration([property: JsonPropertyName("provider_id")] Guid ProviderId);
    sealed record ReportRegistration([property: JsonPropertyName("report_id")] Guid ReportId);
    sealed record CoverageDocument(string Status, bool Complete, string[] Reasons);
}

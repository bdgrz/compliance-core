using Cntryl.Portia;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Cntryl.Portia.Testing;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ClientServiceE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldPreserveServiceHistoryAndDenyOutsiderGivenBrokerHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"service-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"service-outsider-{Guid.NewGuid():N}@example.com");

        // Act
        using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Service tenant",
            slug = $"service-{Guid.NewGuid():N}"[..24],
        }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
        var tenant = await tenantResponse.Content.ReadFromJsonAsync<TenantDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(tenant);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenant.TenantId);
        ProgramRegistrationDocument? program = null;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
            {
                name = "Service program",
                plan = new
                {
                    target_readiness_date = "2027-01-31",
                    target_type_i_as_of_date = "2027-03-31",
                    target_type_ii_start_date = "2027-04-01",
                    target_type_ii_end_date = "2028-03-31",
                    readiness_advisor = "Advisor",
                    audit_firm = (string?)null,
                },
            }, cancellationToken: TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                program = await response.Content.ReadFromJsonAsync<ProgramRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                break;
            }
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(program);
        ServiceRegistrationDocument? service = null;
        using var missingProgram = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{Uuid.CreateVersion4()}", new
        {
            program_id = Guid.NewGuid(),
            name = "Unknown",
            purpose = "Unknown",
            owner_reference = "Operations",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, missingProgram.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{Uuid.CreateVersion4()}", new
            {
                program_id = program.ProgramId,
                name = "Payroll",
                purpose = "Run payroll",
                owner_reference = "Operations",
            }, cancellationToken: TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                service = await response.Content.ReadFromJsonAsync<ServiceRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                break;
            }
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(service);
        ServiceDocument? projected = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                projected = await response.Content.ReadFromJsonAsync<ServiceDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (projected?.Revision == 1)
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal("active", projected?.Status);
        Assert.Equal(program.ProgramId, projected?.ProgramId);
        using var futureServiceRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
        using var invalidServiceRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}?minimum_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var missingServiceRevision = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/client-services/{Guid.NewGuid()}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, futureServiceRevision.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidServiceRevision.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingServiceRevision.StatusCode);
        using var programList = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/program-client-services?program_id={program.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, programList.StatusCode);
        Assert.Contains(service.ServiceId.ToString(), await programList.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.OrdinalIgnoreCase);
        var toolInput = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenant.TenantId,
            ["service_id"] = service.ServiceId,
        };
        await using (var ownerMcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await ownerMcp.When("bdgrz.client-service.get", toolInput, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        await using (var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await outsiderMcp.When("bdgrz.client-service.get", toolInput, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }
        using var denied = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}", Xunit.TestContext.Current.CancellationToken);
        using var deniedFresh = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var hidden = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{Guid.NewGuid()}", Xunit.TestContext.Current.CancellationToken);
        using var deniedList = await outsider.ForTenant(tenant.TenantId).GetAsync("/v1/client-services", Xunit.TestContext.Current.CancellationToken);
        using var deniedProgramList = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/program-client-services?program_id={program.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var deniedCreate = await outsider.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{Uuid.CreateVersion4()}", new
        {
            program_id = program.ProgramId,
            name = "Hidden",
            purpose = "Hidden",
            owner_reference = "Outsider",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var deniedRevise = await outsider.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{service.ServiceId}/revisions/{Uuid.CreateVersion4()}", new
        {
            expected_revision = 1,
            name = "Hidden",
            purpose = "Hidden",
            owner_reference = "Outsider",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var deniedRetire = await outsider.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{service.ServiceId}/retirements/{Uuid.CreateVersion4()}", new { expected_revision = 1, rationale = "Outsider" }, cancellationToken: TestContext.Current.CancellationToken);
        using var deniedHistory = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}/revisions", Xunit.TestContext.Current.CancellationToken);
        using var deniedExactHistory = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/client-service-revision?service_id={service.ServiceId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.Equal(denied.StatusCode, deniedFresh.StatusCode);
        Assert.Equal(hidden.StatusCode, denied.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedProgramList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedCreate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedRevise.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedRetire.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedHistory.StatusCode);
        Assert.Equal(deniedHistory.StatusCode, deniedExactHistory.StatusCode);

        using var changed = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{service.ServiceId}/revisions/{Uuid.CreateVersion4()}", new
        {
            expected_revision = 1,
            name = "Payroll",
            purpose = "Monthly payroll",
            owner_reference = "Finance",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        using var stale = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{service.ServiceId}/revisions/{Uuid.CreateVersion4()}", new
        {
            expected_revision = 1,
            name = "Payroll",
            purpose = "Stale",
            owner_reference = "Finance",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}", Xunit.TestContext.Current.CancellationToken);
            projected = await response.Content.ReadFromJsonAsync<ServiceDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (projected?.Revision == 2)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal("Monthly payroll", projected?.Purpose);
        using var currentServiceRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, currentServiceRevision.StatusCode);
        using var retired = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{service.ServiceId}/retirements/{Uuid.CreateVersion4()}", new { expected_revision = 2, rationale = "Service ended" }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, retired.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}", Xunit.TestContext.Current.CancellationToken);
            projected = await response.Content.ReadFromJsonAsync<ServiceDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (projected?.Revision == 3)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal("retired", projected?.Status);
        using var history = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}/revisions", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        var revisions = await history.Content.ReadFromJsonAsync<ServiceRevisionPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal([1L, 2L, 3L], revisions?.Items.Select(item => item.Revision));
        Assert.Equal("Service ended", revisions?.Items[2].RetirementRationale);
        using var exact = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-service-revision?service_id={service.ServiceId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
        var original = await exact.Content.ReadFromJsonAsync<ServiceRevisionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(1, original?.Revision);
        Assert.Null(original?.RetirementRationale);
        using var anchoredHistory = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/client-services/{service.ServiceId}/revisions?minimum_service_revision=3", Xunit.TestContext.Current.CancellationToken);
        using var futureHistory = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/client-services/{service.ServiceId}/revisions?minimum_service_revision=4", Xunit.TestContext.Current.CancellationToken);
        using var invalidHistory = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/client-services/{service.ServiceId}/revisions?minimum_service_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var futureExact = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-service-revision?service_id={service.ServiceId}&revision=4", Xunit.TestContext.Current.CancellationToken);
        using var invalidExact = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-service-revision?service_id={service.ServiceId}&revision=0", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, anchoredHistory.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, futureHistory.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidHistory.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, futureExact.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidExact.StatusCode);
        var exactToolInput = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenant.TenantId,
            ["service_id"] = service.ServiceId,
            ["revision"] = 1,
        };
        await using (var ownerMcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await ownerMcp.When("bdgrz.client-service.revision.get", exactToolInput, Xunit.TestContext.Current.CancellationToken)
                .ExpectSuccess();
        }
        await using (var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await outsiderMcp.When("bdgrz.client-service.revision.get", exactToolInput, Xunit.TestContext.Current.CancellationToken)
                .ExpectFailure();
        }
    }

    sealed record TenantDocument([property: JsonPropertyName("tenant_id")] string TenantId);
    sealed record ProgramRegistrationDocument([property: JsonPropertyName("program_id")] string ProgramId);
    sealed record ServiceRegistrationDocument([property: JsonPropertyName("service_id")] string ServiceId);
    sealed record ServiceDocument(long Revision, string Purpose, string Status,
        [property: JsonPropertyName("program_id")] string? ProgramId);
    sealed record ServiceRevisionPageDocument(IReadOnlyList<ServiceRevisionDocument> Items);
    sealed record ServiceRevisionDocument(long Revision,
        [property: JsonPropertyName("retirement_rationale")] string? RetirementRationale);
}

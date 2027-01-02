using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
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
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.Providers.Tests;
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
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.UserIdentities.Readers;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "WebIntegration")]
public sealed class ServiceEngagementAcceptanceTransportTests
{
    static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task ShouldAcknowledgeWith202AndReplayExactBodyGivenAcceptanceRoute()
    {
        // Arrange
        await using var factory = Factory();
        var world = await WorldAsync(factory);
        var command = Uuid.CreateVersion4();
        var path = $"/v1/service-engagements/{world.Engagement}/acceptance/{command}";

        // Act
        using var first = await world.Partner.ForTenant(world.Tenant).PutAsync(path, Json("{\"expected_revision\":1}"), TestContext.Current.CancellationToken);
        var firstText = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var process = await AcceptanceFacts.RunAsync(factory.Services, world.Tenant, world.Engagement, command);
        using var retried = await world.Partner.ForTenant(world.Tenant).PutAsync(path, Json("{\"expected_revision\":1}"), TestContext.Current.CancellationToken);
        var retryText = await retried.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var changed = await world.Partner.ForTenant(world.Tenant).PutAsync(path, Json("{\"expected_revision\":2}"), TestContext.Current.CancellationToken);
        using var oldRoute = await world.Partner.ForTenant(world.Tenant).PostAsync($"/v1/service-engagements/{world.Engagement}/acceptance", Json("{\"expected_revision\":1}"), TestContext.Current.CancellationToken);
        using var accepted = await world.Partner.ForTenant(world.Tenant).GetAsync($"/v1/service-engagements/{world.Engagement}/acceptance", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(ProcessState.Completed, process.State);
        Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        Assert.Equal(firstText, retryText);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.True(oldRoute.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        using var document = JsonDocument.Parse(firstText);
        Assert.Equal(command.ToString(), document.RootElement.GetProperty("operation_id").GetString());
        Assert.Equal($"/api/v1/tenants/{world.Tenant}/operations/{command}",
            document.RootElement.GetProperty("status_url").GetString());
        Assert.Equal(document.RootElement.GetProperty("status_url").GetString(), first.Headers.Location?.OriginalString);
        Assert.True(document.RootElement.TryGetProperty("accepted_at", out _));
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        using var view = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("active", view.RootElement.GetProperty("status").GetString());
        Assert.Equal(world.PartnerUser.ToString(), view.RootElement.GetProperty("partner_user_id").GetString());
    }

    [Fact]
    public async Task ShouldAcknowledgeWith202AndReplayExactBodyGivenActualAssignmentRoute()
    {
        // Arrange
        await using var factory = Factory();
        var world = await WorldAsync(factory);
        var accept = Uuid.CreateVersion4();
        using var accepted = await world.Partner.ForTenant(world.Tenant).PutAsync($"/v1/service-engagements/{world.Engagement}/acceptance/{accept}", Json("{\"expected_revision\":1}"), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.Equal(ProcessState.Completed, (await AcceptanceFacts.RunAsync(factory.Services, world.Tenant,
            world.Engagement, accept)).State);
        var assignee = await FirmStaffFacts.RegisterAsync(factory.Services, Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            "advisory", "Synthetic staff source", ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Op"),
            IndependenceHost.At);
        var command = Uuid.CreateVersion4();
        var path = $"/v1/service-engagements/{world.Engagement}/actual-assignments/" +
            $"{assignee.StaffMemberId}/{command}";
        var body = "{\"expected_revision\":2,\"effective_from\":\"" + Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\"}";

        // Act
        using var first = await world.Partner.ForTenant(world.Tenant).PutAsync(path, Json(body), TestContext.Current.CancellationToken);
        var firstText = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var process = await AcceptanceFacts.RunAsync(factory.Services, world.Tenant, world.Engagement, command);
        using var retried = await world.Partner.ForTenant(world.Tenant).PutAsync(path, Json(body), TestContext.Current.CancellationToken);
        using var changed = await world.Partner.ForTenant(world.Tenant).PutAsync(path, Json(body.Replace("\"expected_revision\":2",
            "\"expected_revision\":3", StringComparison.Ordinal)), TestContext.Current.CancellationToken);
        using var duplicate = await world.Partner.ForTenant(world.Tenant).PutAsync($"/v1/service-engagements/{world.Engagement}/actual-assignments/" +
            $"{assignee.StaffMemberId}/{Uuid.CreateVersion4()}", Json(body.Replace("\"expected_revision\":2",
                "\"expected_revision\":3", StringComparison.Ordinal)), TestContext.Current.CancellationToken);
        using var current = await world.Partner.ForTenant(world.Tenant).GetAsync($"/v1/service-engagements/{world.Engagement}/acceptance", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(ProcessState.Completed, process.State);
        Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        Assert.Equal(firstText, await retried.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var document = JsonDocument.Parse(firstText);
        Assert.Equal(command.ToString(), document.RootElement.GetProperty("operation_id").GetString());
        Assert.Equal(document.RootElement.GetProperty("status_url").GetString(), first.Headers.Location?.OriginalString);
        using var view = JsonDocument.Parse(await current.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, view.RootElement.GetProperty("assignments").GetArrayLength());
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("malformed")]
    public async Task ShouldRejectGivenMissingOrMalformedRouteIdentity(string identity)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(client, "acceptance-routes@example.com");
        var api = client.ForTenant(Uuid.CreateVersion4());
        const string path = "/v1/service-engagements";
        var engagement = Uuid.CreateVersion4();

        // Act
        using var accept = await api.PutAsync($"{path}/{engagement}/acceptance/{identity}", Json("{\"expected_revision\":1}"), cancellationToken: TestContext.Current.CancellationToken);
        using var assign = await api.PutAsync(
            $"{path}/{engagement}/actual-assignments/{Uuid.CreateVersion4()}/{identity}", Json(Assignment()), cancellationToken: TestContext.Current.CancellationToken);
        using var assignStaff = await api.PutAsync(
            $"{path}/{engagement}/actual-assignments/{identity}/{Uuid.CreateVersion4()}", Json(Assignment()), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, accept.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, assign.StatusCode);
        Assert.True(assignStaff.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden,
            assignStaff.StatusCode.ToString());
    }

    [Fact]
    public async Task ShouldDenyBothRoutesGivenCallerWithoutCurrentPartnerDesignationAndRejectOldAssignmentRoute()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(client, "acceptance-denied@example.com");
        var api = client.ForTenant(Uuid.CreateVersion4());
        var path = $"/v1/service-engagements/{Uuid.CreateVersion4()}";

        // Act
        using var accept = await api.PutAsync($"{path}/acceptance/{Uuid.CreateVersion4()}", Json("{\"expected_revision\":1}"), cancellationToken: TestContext.Current.CancellationToken);
        using var assign = await api.PutAsync(
            $"{path}/actual-assignments/{Uuid.CreateVersion4()}/{Uuid.CreateVersion4()}", Json(Assignment()), cancellationToken: TestContext.Current.CancellationToken);
        using var oldAssign = await api.PostAsync($"{path}/actual-assignments", Json(Assignment()), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, accept.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, assign.StatusCode);
        Assert.True(oldAssign.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
    }

    static async Task<World> WorldAsync(WebApplicationFactory<Program> factory)
    {
        var partner = factory.CreateClient();
        var client = factory.CreateClient();
        var partnerUser = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(partner, "acceptance-partner@example.com"),
            CultureInfo.InvariantCulture);
        await TenantInvitationTestSupport.LoginAsync(client, "acceptance-client@example.com");
        var tenant = Uuid.CreateVersion4();
        await PersonalDecisionFacts.SeedPartnerAsync(factory.Services, tenant, null, "advisory", partnerUser);
        var lead = await FirmStaffFacts.RegisterAsync(factory.Services, Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            "advisory", "Synthetic staff source", ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Op"),
            IndependenceHost.At);
        var engagement = Uuid.CreateVersion4();
        using var created = await client.ForTenant(tenant).PutAsync($"/v1/service-engagements/{engagement}",
            Json("{\"expected_revision\":0,\"content\":{\"practice\":\"advisory\",\"scope\":\"Synthetic scope\"," +
                "\"period_start\":\"2026-01-01\",\"period_end\":null,\"engagement_lead_staff_member_id\":\"" +
                lead.StaffMemberId + "\"}}"));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var service = Uuid.CreateVersion4();
        using var recorded = await client.ForTenant(tenant).PutAsync($"/v1/nonattest-services/{service}",
            Json("{\"expected_service_epoch\":0,\"content\":{\"service_engagement_id\":\"" + Uuid.CreateVersion4() +
                "\",\"service_type\":\"design\",\"started_on\":\"2026-01-01\",\"ended_on\":null," +
                "\"firm_staff_member_ids\":[\"" + Uuid.CreateVersion4() + "\"],\"involved_management_functions\":false," +
                "\"source_reference\":\"Synthetic source\"}}"));
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        var acknowledgement = Uuid.CreateVersion4();
        using var acknowledged = await client.ForTenant(tenant).PutAsync($"/v1/service-engagements/{engagement}/management-acknowledgements/{acknowledgement}",
            Json("{\"expected_engagement_revision\":1,\"complete_service_record_ids\":[\"" + service +
                "\"],\"statement\":\"I retain management responsibility.\",\"expected_service_epoch\":1}"));
        Assert.Equal(HttpStatusCode.Accepted, acknowledged.StatusCode);
        Assert.Equal(ProcessState.Completed, (await PersonalDecisionFacts.RunAsync(factory.Services, tenant, engagement,
            acknowledgement)).State);
        return new World(partner, tenant, engagement, partnerUser);
    }

    static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    static string Assignment() => "{\"expected_revision\":1,\"effective_from\":\"" +
        Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\"}";

    static WebApplicationFactory<Program> Factory() => ProviderHttpMcpTests.CreateFactory()
        .WithWebHostBuilder(builder =>
        {
            var values = new Dictionary<string, string?>();
            ProfessionalDutyAssertionTestIssuer.AddConfiguration(values);
            foreach (var (key, value) in values)
                builder.UseSetting(key, value);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPermissionAuthorizer>();
                services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(true));
                services.RemoveAll<IPlatformUserDirectoryReader>();
                services.AddSingleton<IPlatformUserDirectoryReader, ExistingUsers>();
            });
        });

    sealed record World(HttpClient Partner, Uuid Tenant, Uuid Engagement, Uuid PartnerUser);

    sealed class ExistingUsers : IPlatformUserDirectoryReader
    {
        public ValueTask<bool> ExistsAsync(Uuid userId, CancellationToken ct = default) => ValueTask.FromResult(true);
    }
}

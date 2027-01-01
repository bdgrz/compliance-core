using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Badger;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Tests.Testing;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class SplitHostInvitationDeliveryE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldDeliverCommittedInvitationGivenWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-invitation-restart-{Guid.NewGuid():N}";
        using var firstWorker = CreateWorker(applicationName);
        await firstWorker.StartAsync(TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        var priorMode = TestHostMode.Current;
        HttpClient client;
        try
        {
            TestHostMode.Set("api");
            client = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(priorMode);
        }
        using var administrator = client;
        await TenantInvitationTestSupport.LoginAsync(administrator,
            $"administrator-{Guid.NewGuid():N}@example.com");
        using var registered = await administrator.PostAsJsonAsync("/api/v1/tenants", new
        {
            name = "Invitation Restart",
            slug = $"invite-restart-{Guid.NewGuid():N}"[..24],
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
        var registration = await registered.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(registration);
        var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        var adminAccess = HttpStatusCode.Forbidden;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administrator.GetAsync(
                $"/api/v1/tenants/{tenantId}/teams/{BuiltInRbac.AdministratorsTeamId(tenantId)}", Xunit.TestContext.Current.CancellationToken);
            adminAccess = response.StatusCode;
            if (adminAccess == HttpStatusCode.OK)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(HttpStatusCode.OK, adminAccess);

        // Act: no worker is present when the API commits the invitation.
        await firstWorker.StopAsync(TestContext.Current.CancellationToken);
        var invitee = $"member-{Guid.NewGuid():N}@example.com";
        var invitationId = Uuid.CreateVersion4();
        using var invited = await administrator.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/member-invitations/{invitationId}", new
        {
            email_address = invitee,
            built_in_role = BuiltInRbac.ComplianceParticipationRole,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, invited.StatusCode);
        Assert.False(factory.Services.GetRequiredService<MockTenantInvitationDelivery>()
            .TryGetLatest(tenantId, invitee, out _));
        using var restartedWorker = CreateWorker(applicationName);
        await restartedWorker.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        try
        {
            var delivery = restartedWorker.Services.GetRequiredService<MockTenantInvitationDelivery>();
            string? token = null;
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline &&
                   !delivery.TryGetLatest(tenantId, invitee, out token))
                await Task.Delay(250, TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrEmpty(token));

            InvitationPage? page = null;
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await administrator.GetAsync(
                    $"/api/v1/tenants/{tenantId}/member-invitations?email_address=" +
                    Uri.EscapeDataString(invitee), Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    page = await response.Content.ReadFromJsonAsync<InvitationPage>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (page?.Items.SingleOrDefault()?.DeliveryStatus == "delivered")
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal("delivered", Assert.Single(page!.Items).DeliveryStatus);
            var process = await restartedWorker.Services.GetRequiredService<IProcessRecordStore>().ReadAsync(await ProcessKeys.FindAsync(restartedWorker.Services, TenantInvitationDeliveryProcess.Name,
                    tenantId.ToString(), invitationId), TestContext.Current.CancellationToken);
            Assert.Equal(ProcessState.Completed, process?.State);
        }
        finally
        {
            await restartedWorker.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    IHost CreateWorker(string applicationName)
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

    sealed record Registration([property: JsonPropertyName("tenant_id")] string TenantId);
    sealed record InvitationPage([property: JsonPropertyName("items")] Invitation[] Items);
    sealed record Invitation([property: JsonPropertyName("delivery_status")] string DeliveryStatus);
}

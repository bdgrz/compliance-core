using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class MemberAccessE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldExplainSelectedRoleGivenAcceptedMemberInvitation(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-member-access-{Guid.NewGuid():N}";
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
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var priorMode = TestHostMode.Current;
            HttpClient administrator;
            HttpClient invitee;
            try
            {
                if (splitHosts)
                    TestHostMode.Set("api");
                administrator = factory.CreateClient();
                invitee = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(priorMode);
            }
            using (administrator)
            using (invitee)
            {
                var adminEmail = $"member-admin-{Guid.NewGuid():N}@example.com";
                var inviteeEmail = $"member-invitee-{Guid.NewGuid():N}@example.com";
                await TenantInvitationTestSupport.LoginAsync(administrator, adminEmail);
                var inviteeId = await TenantInvitationTestSupport.LoginAsync(invitee, inviteeEmail);
                using var registered = await administrator.PostAsJsonAsync("/api/v1/tenants", new
                {
                    name = "Member access tenant",
                    slug = $"member-access-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
                var tenant = await registered.Content.ReadFromJsonAsync<TenantDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                Assert.NotNull(tenant);
                var tenantId = Uuid.Parse(tenant.TenantId, CultureInfo.InvariantCulture);
                var accessPath = $"/api/v1/tenants/{tenantId}/members/{inviteeId}/access";
                var expectedAccessPath = $"{accessPath}?expected_built_in_role=" +
                    BuiltInRbac.ComplianceManagementRole;
                var invitePath = $"/api/v1/tenants/{tenantId}/member-invitations";
                var invitationStatusPath = $"{invitePath}?email_address=" +
                    Uri.EscapeDataString(inviteeEmail);
                var administratorDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
                var adminAccess = HttpStatusCode.Forbidden;
                while (DateTimeOffset.UtcNow < administratorDeadline)
                {
                    using var response = await administrator.GetAsync(
                        $"/api/v1/tenants/{tenantId}/teams/{BuiltInRbac.AdministratorsTeamId(tenantId)}", Xunit.TestContext.Current.CancellationToken);
                    adminAccess = response.StatusCode;
                    if (adminAccess == HttpStatusCode.OK)
                        break;
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Equal(HttpStatusCode.OK, adminAccess);
                using var beforeInvitation = await administrator.GetAsync(invitationStatusPath, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, beforeInvitation.StatusCode);
                Assert.Empty((await beforeInvitation.Content.ReadFromJsonAsync<InvitationPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken))!.Items);

                // Act
                var inviteeInvitationId = Uuid.CreateVersion4();
                using var deniedInvite = await invitee.PutAsJsonAsync($"{invitePath}/{Uuid.CreateVersion4()}", new
                {
                    email_address = inviteeEmail,
                    built_in_role = BuiltInRbac.ComplianceManagementRole,
                }, cancellationToken: TestContext.Current.CancellationToken);
                using var invalidRole = await administrator.PutAsJsonAsync($"{invitePath}/{Uuid.CreateVersion4()}", new
                {
                    email_address = inviteeEmail,
                    built_in_role = "unapproved_role",
                }, cancellationToken: TestContext.Current.CancellationToken);
                using var invited = await administrator.PutAsJsonAsync($"{invitePath}/{inviteeInvitationId}", new
                {
                    email_address = inviteeEmail,
                    built_in_role = BuiltInRbac.ComplianceManagementRole,
                }, cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                Assert.Equal(HttpStatusCode.NotFound, deniedInvite.StatusCode);
                Assert.Equal(HttpStatusCode.BadRequest, invalidRole.StatusCode);
                Assert.Equal(HttpStatusCode.NoContent, invited.StatusCode);
                using var deniedStatus = await invitee.GetAsync(invitationStatusPath, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NotFound, deniedStatus.StatusCode);
                InvitationPageDocument? pendingInvitations = null;
                var invitationDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < invitationDeadline)
                {
                    using var response = await administrator.GetAsync(invitationStatusPath, Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    pendingInvitations = await response.Content.ReadFromJsonAsync<InvitationPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (pendingInvitations?.Items.SingleOrDefault()?.Status == "pending")
                    {
                        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
                        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
                        break;
                    }
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Equal("pending", Assert.Single(pendingInvitations!.Items).Status);
                var delivery = splitHosts
                    ? worker!.Services.GetRequiredService<MockTenantInvitationDelivery>()
                    : factory.Services.GetRequiredService<MockTenantInvitationDelivery>();
                string? token = null;
                var deliveryDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < deliveryDeadline &&
                       !delivery.TryGetLatest(tenantId, inviteeEmail, out token))
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                Assert.NotNull(token);
                await TenantInvitationTestSupport.VerifyEmailAsync(factory, invitee,
                    inviteeId, inviteeEmail,
                    splitHosts ? worker!.Services.GetRequiredService<MockEmailChallengeDelivery>() : null);
                using var accepted = await invitee.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{inviteeInvitationId}/acceptance", new { email_address = inviteeEmail, token }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);

                MemberAccessDocument? explanation = null;
                var accessDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < accessDeadline)
                {
                    using var response = await administrator.GetAsync(expectedAccessPath, Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        explanation = await response.Content.ReadFromJsonAsync<MemberAccessDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        if (explanation?.EffectivePermissions.Contains(RbacPermissions.ProgramManage) == true)
                            break;
                    }
                    else
                        Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict,
                            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.NotNull(explanation);
                Assert.Equal(inviteeId, explanation.UserId);
                Assert.Contains(RbacPermissions.TenantAccess, explanation.EffectivePermissions);
                Assert.DoesNotContain(RbacPermissions.TenantRbacManage,
                    explanation.EffectivePermissions);
                Assert.Contains(explanation.Paths, path =>
                    path.TeamName == BuiltInRbac.PowerUsersTeamName &&
                    path.RoleName == BuiltInRbac.ComplianceManagementRoleName);
                InvitationPageDocument? activeInvitations = null;
                var activationDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < activationDeadline)
                {
                    using var response = await administrator.GetAsync(invitationStatusPath, Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    activeInvitations = await response.Content.ReadFromJsonAsync<InvitationPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (activeInvitations?.Items.SingleOrDefault()?.Status == "active")
                        break;
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Equal("active", Assert.Single(activeInvitations!.Items).Status);
                Assert.Equal(inviteeId, activeInvitations.Items[0].AcceptedUserId);
                using var deniedRead = await invitee.GetAsync(accessPath, Xunit.TestContext.Current.CancellationToken);
                using var missingRead = await administrator.GetAsync(
                    $"/api/v1/tenants/{tenantId}/members/{Uuid.CreateVersion4()}/access", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Forbidden, deniedRead.StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, missingRead.StatusCode);
                using var invalidExpectation = await administrator.GetAsync(
                    $"{accessPath}?expected_built_in_role=unapproved_role", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.BadRequest, invalidExpectation.StatusCode);

                await using var mcp = await McpScenario.ConnectAsync(administrator,
                    new Uri(administrator.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                _ = await mcp.When("bdgrz.member.access.get", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["user_id"] = Uuid.Parse(inviteeId, CultureInfo.InvariantCulture),
                    ["expected_built_in_role"] = BuiltInRbac.ComplianceManagementRole,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                _ = await mcp.When("bdgrz.tenant-invitation.list", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["email_address"] = inviteeEmail,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            }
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

    sealed record TenantDocument([property: JsonPropertyName("tenant_id")] string TenantId);

    sealed record MemberAccessDocument(
        [property: JsonPropertyName("user_id")] string UserId,
        [property: JsonPropertyName("paths")] IReadOnlyList<MemberAccessPathDocument> Paths,
        [property: JsonPropertyName("effective_permissions")]
        IReadOnlyList<string> EffectivePermissions);

    sealed record MemberAccessPathDocument(
        [property: JsonPropertyName("team_name")] string TeamName,
        [property: JsonPropertyName("role_name")] string RoleName);

    sealed record InvitationPageDocument(
        [property: JsonPropertyName("items")] IReadOnlyList<InvitationDocument> Items);

    sealed record InvitationDocument(
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("accepted_user_id")] string? AcceptedUserId);
}

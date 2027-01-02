using System.Net;
using System.Net.Http.Json;
using System.Text;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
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
using Badger.Host.Mcp;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Exports.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.Tenants.Tests;

[Trait("Category", "WebIntegration")]
public sealed class TenantInvitationTransportTests
{
    const string InvitationId = "b4eb443f-94d4-4ca6-aec8-06d7946ff1da";
    const string AnotherId = "dc97120d-631c-4aa7-ae05-ecf9e5d18791";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReplayInvitationAndAppendOnceGivenHttpOrMcpRetries(bool mcp)
    {
        // Arrange
        await using var api = mcp ? null : Factory();
        await using var tools = mcp ? McpFactory() : null;
        var services = api?.Services ?? tools!.Services;
        using var client = api?.CreateClient() ?? tools!.CreateClient();
        if (mcp)
            await McpHostSession.SignInAsync(client, services, "invitation-transport");
        else
            await LoginAsync(client);
        await using var scenario = mcp ? await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken) : null;
        var tenant = Uuid.CreateVersion4();
        var invitation = Uuid.CreateVersion4();
        await SendAsync();

        // Act
        await SendAsync();
        var facts = new List<DomainEvent>();
        await foreach (var record in services.GetRequiredService<IEventStore>()
                           .ReadAsync(new TenantInvitation(tenant, invitation).Stream, 0))
            facts.Add(record.Event);

        // Assert
        var invited = Assert.IsType<TenantMemberInvited>(Assert.Single(facts));
        Assert.Equal(invitation, invited.InvitationId);
        Assert.Equal("transport@example.com", invited.EmailAddress);

        async Task SendAsync()
        {
            if (scenario is not null)
            {
                await scenario.When("bdgrz.organization-member.invite", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.ToString(),
                    ["invitation_id"] = invitation.ToString(),
                    ["email_address"] = "transport@example.com",
                    ["built_in_role"] = BuiltInRbac.ComplianceManagementRole,
                }).ExpectSuccess();
                return;
            }

            using var response = await client.ForTenant(tenant).PutAsJsonAsync($"/v1/member-invitations/{invitation}",
                new { email_address = "transport@example.com", built_in_role = BuiltInRbac.ComplianceManagementRole });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("malformed", "", HttpStatusCode.BadRequest)]
    [InlineData("00000000-0000-0000-0000-000000000000", "", HttpStatusCode.BadRequest)]
    [InlineData(InvitationId, "", HttpStatusCode.OK)]
    [InlineData(InvitationId, ",\"invitation_id\":\"" + InvitationId + "\"", HttpStatusCode.OK)]
    [InlineData(InvitationId, ",\"invitation_id\":\"" + AnotherId + "\"", HttpStatusCode.BadRequest)]
    [InlineData(InvitationId, ",\"invitation_id\":null", HttpStatusCode.BadRequest)]
    [InlineData(InvitationId, ",\"invitation_id\":\"malformed\"", HttpStatusCode.BadRequest)]
    public async Task ShouldValidateRequiredRouteIdentityGivenAnAuthorizedHttpInvitation(
        string invitationId, string duplicate, HttpStatusCode expected)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        using var body = new StringContent("{\"email_address\":\"route@example.com\",\"built_in_role\":\"" +
            BuiltInRbac.ComplianceManagementRole + "\"" + duplicate + "}", Encoding.UTF8, "application/json");

        // Act
        using var response = await client.ForTenant(tenant).PutAsync($"/v1/member-invitations/{invitationId}", body, cancellationToken: TestContext.Current.CancellationToken);
        var facts = new List<DomainEvent>();
        if (Uuid.TryParse(invitationId, System.Globalization.CultureInfo.InvariantCulture, out var parsed) &&
            parsed != Uuid.Empty)
        {
            try
            {
                await foreach (var record in factory.Services.GetRequiredService<IEventStore>()
                                   .ReadAsync(new TenantInvitation(tenant, parsed).Stream, 0))
                    facts.Add(record.Event);
            }
            catch (InvalidOperationException)
            {
                // An unknown stream reads as empty.
            }
        }

        // Assert
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.OK ? 1 : 0, facts.Count);
    }

    [Theory]
    [InlineData("invitations")]
    [InlineData("member-invitations")]
    [InlineData("guest-invitations")]
    public async Task ShouldRetireTheOldInvitationCreationRoutesGivenIdentifiedInvitationCommands(string collection)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var path = $"/v1/{collection}";

        // Act
        using var post = await client.ForTenant(Uuid.CreateVersion4()).PostAsJsonAsync(path, new { email_address = "retired@example.com" }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(post.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, post.StatusCode.ToString());
    }

    [Fact]
    public async Task ShouldRetireTheOldAcceptanceRouteGivenRouteBoundInvitationId()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);

        // Act
        using var post = await client.ForTenant(Uuid.CreateVersion4()).PostAsJsonAsync("/v1/invitations/acceptance",
            new { email_address = "retired@example.com", token = "token" }, cancellationToken: TestContext.Current.CancellationToken);
        using var put = await client.ForTenant(Uuid.CreateVersion4()).PutAsJsonAsync("/v1/invitations/acceptance",
            new { email_address = "retired@example.com", token = "token" }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(post.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, post.StatusCode.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
    }

    [Theory]
    [InlineData("malformed")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task ShouldRejectMalformedRouteIdentityGivenAcceptance(string invitationId)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);

        // Act
        using var response = await client.ForTenant(Uuid.CreateVersion4()).PutAsJsonAsync(
            $"/v1/invitations/{invitationId}/acceptance",
            new { email_address = "route@example.com", token = "token" }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("bdgrz.tenant-member.invite", null)]
    [InlineData("bdgrz.tenant-member.invite", "malformed")]
    [InlineData("bdgrz.organization-member.invite", null)]
    [InlineData("bdgrz.organization-member.invite", "00000000-0000-0000-0000-000000000000")]
    [InlineData("bdgrz.tenant.guest-consultant.invite", null)]
    [InlineData("bdgrz.tenant.guest-consultant.invite", "malformed")]
    public async Task ShouldRejectMissingOrInvalidTypedIdentityGivenMcpInput(string tool, string? invitationId)
    {
        // Arrange
        await using var factory = McpFactory();
        using var client = factory.CreateClient();
        await McpHostSession.SignInAsync(client, factory.Services, "invitation-transport");
        await using var scenario = await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);
        var arguments = new Dictionary<string, object?>
        {
            ["tenant_id"] = Uuid.CreateVersion4().ToString(),
            ["email_address"] = "mcp@example.com",
            ["affiliation"] = "client_personnel",
            ["built_in_role"] = BuiltInRbac.ComplianceManagementRole,
            ["program_ids"] = new[] { Uuid.CreateVersion4().ToString() },
            ["expires_on"] = "2027-01-31",
        };
        if (invitationId is not null)
            arguments["invitation_id"] = invitationId;

        // Act
        var tools = await scenario.ListTools(TestContext.Current.CancellationToken);
        var result = await scenario.When(tool, arguments, TestContext.Current.CancellationToken);

        // Assert
        var listed = Assert.Single(tools, item => item.Name == tool);
        Assert.Contains("invitation_id", listed.InputSchema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
        Assert.True(result.IsError);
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
        using var body = new StringContent("{\"email_address\":\"invitation-transport@example.com\"}", Encoding.UTF8,
            "application/json");
        using var response = await client.PostAsync("/v1/developer-user-sessions", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

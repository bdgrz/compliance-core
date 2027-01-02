using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Authentication.Tests;

/// <summary>ADR 0009: each trusted OIDC issuer is validated directly with its own keys.</summary>
[Trait("Category", "WebIntegration")]
public sealed class MultipleTrustedIssuerWebTests
{
    const string FirmIssuer = "https://firm-issuer.example/";
    const string ClientIssuer = "https://client-issuer.example/";
    const string FirmSecret = "firm-issuer-test-signing-key-00000001";
    const string ClientSecret = "client-issuer-test-signing-key-0000001";

    [Fact]
    public async Task ShouldBindSeparateUsersGivenSameSubjectFromTwoTrustedIssuers()
    {
        // Arrange
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // Act
        using var firm = await ContinueAsync(client, Token(FirmIssuer, FirmSecret, "shared-subject"));
        using var clientIssuer = await ContinueAsync(client,
            Token(ClientIssuer, ClientSecret, "shared-subject"));
        using var firmAgain = await ContinueAsync(client, Token(FirmIssuer, FirmSecret, "shared-subject"));

        // Assert
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK),
            (firm.StatusCode, clientIssuer.StatusCode, firmAgain.StatusCode));
        var firmUser = await firm.Content.ReadFromJsonAsync<IdentityDocument>(TestContext.Current.CancellationToken);
        var clientUser = await clientIssuer.Content.ReadFromJsonAsync<IdentityDocument>(TestContext.Current.CancellationToken);
        var firmReplay = await firmAgain.Content.ReadFromJsonAsync<IdentityDocument>(TestContext.Current.CancellationToken);
        Assert.NotNull(firmUser);
        Assert.NotNull(clientUser);
        Assert.NotEqual(firmUser.UserId, clientUser.UserId);
        Assert.Equal(firmUser.UserId, firmReplay?.UserId);
    }

    [Fact]
    public async Task ShouldConfigureEachSchemeFromItsOwnResourceGivenTwoTrustedIssuers()
    {
        // Arrange
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // Act
        var options = factory.Services.GetRequiredService<
            Microsoft.Extensions.Options.IOptionsMonitor<JwtBearerOptions>>();
        var firm = options.Get("BdgrzResource0");
        var clientIssuer = options.Get("BdgrzResource1");

        // Assert
        Assert.Equal((FirmIssuer, "compliance-api"), (firm.Authority, firm.Audience));
        Assert.Equal((ClientIssuer, "compliance-api"), (clientIssuer.Authority, clientIssuer.Audience));
        Assert.All([firm, clientIssuer], scheme =>
        {
            Assert.True(scheme.TokenValidationParameters.ValidateIssuer);
            Assert.True(scheme.TokenValidationParameters.ValidateAudience);
            Assert.True(scheme.TokenValidationParameters.ValidateIssuerSigningKey);
            Assert.True(scheme.RequireHttpsMetadata);
            Assert.False(scheme.MapInboundClaims);
        });
    }

    [Fact]
    public async Task ShouldRejectTokenGivenIssuerSignedWithAnotherIssuersKey()
    {
        // Arrange
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // Act
        using var crossSigned = await ContinueAsync(client, Token(ClientIssuer, FirmSecret, "subject"));
        using var untrusted = await ContinueAsync(client,
            Token("https://untrusted-issuer.example/", FirmSecret, "subject"));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, crossSigned.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, untrusted.StatusCode);
    }

    static async Task<HttpResponseMessage> ContinueAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/oidc-user-sessions")
        {
            Content = JsonContent.Create(new { }),
        };
        request.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request, CancellationToken.None);
    }

    static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            ProductionEmailDeliveryTestConfiguration.Apply(builder);
            builder.UseSetting("Compliance:WorkDigest:ApplicationOrigin", "https://app.example.com");
            builder.UseSetting("Compliance:WorkDigest:ClientWorkItemRouteTemplate",
                "/tenants/{tenant_id}/{tenant_slug}/programs/{program_id}/work-items/{work_item_id}");
            builder.UseSetting("Compliance:Authentication:Mode", "External");
            builder.UseSetting("Compliance:Authentication:Authority", FirmIssuer);
            builder.UseSetting("Compliance:Authentication:ClientId", "compliance-spa");
            // Resource schemes are numbered in configuration-key order.
            builder.UseSetting("Compliance:Authentication:Resources:A-Firm:Audience", "compliance-api");
            builder.UseSetting("Compliance:Authentication:Resources:B-Client:Authority", ClientIssuer);
            builder.UseSetting("Compliance:Authentication:Resources:B-Client:Audience", "compliance-api");
            builder.UseSetting("BDGRZ_SESSION_SIGNING_KEY", "bdgrz-test-session-signing-key-000001");
            builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
            builder.UseSetting("Fitz:ApplicationName", "compliance-multi-issuer-tests");
            builder.ConfigureServices(services =>
            {
                foreach (var descriptor in services.Where(item =>
                             item.ServiceType == typeof(IHostedService)).ToArray())
                    services.Remove(descriptor);
                services.RemoveAll<IEventStore>();
                services.AddSingleton<IEventStore, InMemoryEventStore>();
                TrustIssuer(services, "BdgrzResource0", FirmSecret);
                TrustIssuer(services, "BdgrzResource1", ClientSecret);
            });
        });

    static void TrustIssuer(IServiceCollection services, string scheme, string secret) =>
        services.PostConfigure<JwtBearerOptions>(scheme, options =>
        {
            // Replaces only metadata discovery. The expected issuer comes from the scheme's
            // configured Authority and the audience from its configured Audience.
            var metadata = new OpenIdConnectConfiguration { Issuer = options.Authority };
            metadata.SigningKeys.Add(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)));
            options.Configuration = metadata;
            options.ConfigurationManager =
                new Microsoft.IdentityModel.Protocols.StaticConfigurationManager<OpenIdConnectConfiguration>(
                    metadata);
        });

    static string Token(string issuer, string secret, string subject)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(issuer, "compliance-api",
            [new Claim(JwtRegisteredClaimNames.Sub, subject)], now.AddMinutes(-1),
            now.AddMinutes(30), new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    sealed record IdentityDocument(
        [property: JsonPropertyName("user_identity_id")] string UserIdentityId,
        [property: JsonPropertyName("user_id")] string UserId);
}

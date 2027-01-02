using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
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
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Exports.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.UserIdentities.Tests;

/// <summary>The tenant identity-provider routes: caller-chosen command identities, exact retries and retired routes.</summary>
[Trait("Category", "WebIntegration")]
public sealed class TenantIdentityProviderTransportTests
{
    const string Reference = "vault://tenant/idp/credential-v1";
    static readonly string[] Audiences = ["client-app"];

    [Fact]
    public async Task ShouldAcceptEveryProviderCommandOnceGivenExactHttpRetries()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var provider = Uuid.CreateVersion4();
        var configure = Uuid.CreateVersion4();
        var rotate = Uuid.CreateVersion4();
        var disable = Uuid.CreateVersion4();
        var root = $"/v1/identity-providers/{provider}";

        // Act
        var configured = await PutTwiceAsync($"/v1/identity-provider-configurations/{configure}", new
        {
            provider_connection_id = provider.ToString(),
            issuer = "https://idp.example.test",
            client_id = "client-app",
            encrypted_credential_reference = Reference,
            allowed_audiences = Audiences,
            expected_revision = 0,
        });
        var tested = await PutTwiceAsync($"{root}/tests/oidc-check", new { expected_revision = 1 });
        var rotated = await PutTwiceAsync($"{root}/credential-rotations/{rotate}", new
        {
            encrypted_credential_reference = "vault://tenant/idp/credential-v2",
            rotation_reference = "rotation-1",
            expected_revision = 2,
        });
        var disabled = await PutTwiceAsync($"/v1/identity-provider-disablements/{disable}",
            new { provider_connection_id = provider.ToString(), expected_revision = 3, rationale = "The client retired this provider." });
        var facts = await FactsAsync(factory, tenant, provider);

        // Assert
        Assert.All(new[] { configured, tested, rotated, disabled }, status => Assert.Equal(HttpStatusCode.OK, status));
        Assert.Collection(facts,
            fact => Assert.Equal(configure, Assert.IsType<TenantIdentityProviderConfigured>(fact).Operation.LogicalId),
            fact => Assert.Equal(TestTenantIdentityProvider.TestId(provider, "oidc-check"),
                Assert.IsType<TenantIdentityProviderTestRequested>(fact).Operation.LogicalId),
            fact => Assert.Equal(rotate, Assert.IsType<TenantIdentityProviderCredentialsRotated>(fact).Operation.LogicalId),
            fact => Assert.Equal(disable, Assert.IsType<TenantIdentityProviderDisabled>(fact).Operation.LogicalId));

        async Task<HttpStatusCode> PutTwiceAsync(string path, object body)
        {
            using var first = await client.ForTenant(tenant).PutAsJsonAsync(path, body);
            using var retry = await client.ForTenant(tenant).PutAsJsonAsync(path, body);
            Assert.Equal(first.StatusCode, retry.StatusCode);
            return first.StatusCode;
        }
    }

    [Fact]
    public async Task ShouldConflictAndKeepTheCredentialReferenceOutOfFactsGivenChangedIntentOnTheSameCommandIdentity()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var provider = Uuid.CreateVersion4();
        var path = $"/v1/identity-provider-configurations/{Uuid.CreateVersion4()}";
        var body = new
        {
            provider_connection_id = provider.ToString(),
            issuer = "https://idp.example.test",
            client_id = "client-app",
            encrypted_credential_reference = Reference,
            allowed_audiences = Audiences,
            expected_revision = 0,
        };
        using var first = await client.ForTenant(tenant).PutAsJsonAsync(path, body, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        using var changed = await client.ForTenant(tenant).PutAsJsonAsync(path, new
        {
            provider_connection_id = provider.ToString(),
            issuer = "https://other-idp.example.test",
            client_id = "client-app",
            encrypted_credential_reference = Reference,
            allowed_audiences = Audiences,
            expected_revision = 0,
        }, cancellationToken: TestContext.Current.CancellationToken);
        var facts = await FactsAsync(factory, tenant, provider);

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        var configured = Assert.IsType<TenantIdentityProviderConfigured>(Assert.Single(facts));
        Assert.DoesNotContain("vault://", JsonSerializer.Serialize(configured,
            ComplianceCoreJsonContext.Default.TenantIdentityProviderConfigured), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/v1/identity-providers/{p}")]
    [InlineData("/v1/identity-providers/{p}/tests")]
    [InlineData("/v1/identity-providers/{p}/credential-rotations")]
    [InlineData("/v1/identity-providers/{p}/disable")]
    public async Task ShouldRetireTheOldProviderRoutesGivenIdentifiedProviderCommands(string template)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var provider = Uuid.CreateVersion4();
        var path = template.Replace("{p}", provider.ToString());

        // Act
        using var post = await client.ForTenant(tenant).PostAsJsonAsync(path, new { expected_revision = 0 }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.False(post.IsSuccessStatusCode);
        Assert.Empty(await FactsAsync(factory, tenant, provider));
    }

    static async Task<List<DomainEvent>> FactsAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        Uuid tenant, Uuid provider)
    {
        var facts = new List<DomainEvent>();
        try
        {
            await foreach (var record in factory.Services.GetRequiredService<IEventStore>()
                               .ReadAsync(new TenantIdentityProvider(tenant, provider).Stream, 0))
                facts.Add(record.Event);
        }
        catch (InvalidOperationException)
        {
            // An unknown stream reads as empty.
        }

        return facts;
    }

    static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Factory() => ProviderHttpMcpTests.CreateFactory()
        .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IPermissionAuthorizer>();
            services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(true));
        }));

    static async Task LoginAsync(HttpClient client)
    {
        using var login = await client.PostAsJsonAsync("/v1/developer-user-sessions",
            new { email_address = "provider-transport@example.com" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }
}

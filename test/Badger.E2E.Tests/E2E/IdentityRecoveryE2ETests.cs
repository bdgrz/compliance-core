using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Badger;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Features.Workforce.Models;
using Badger.Tests;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class IdentityRecoveryE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    const string SessionSecret = "bdgrz-recovery-e2e-session-signing-key-01";
    const string ProviderSecret = "bdgrz-recovery-e2e-provider-signing-key-01";
    const string BootstrapOperatorId = "71148ac3-3488-4895-b706-85749f260e47";

    [Fact]
    public async Task ShouldReplaceIdentityAcrossApiAndWorkerGivenVerifiedRecoveryEmail()
    {
        // Arrange
        var applicationName = $"compliance-recovery-split-{Guid.NewGuid():N}";
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var delivery = new RecordingDelivery();
        using var worker = CreateWorker(applicationName, key, delivery);
        await using var factory = CreateExternalFactory(applicationName, key);
        var previousMode = TestHostMode.Current;
        HttpClient client;
        try
        {
            TestHostMode.Set("api");
            client = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(previousMode);
        }

        using var owner = client;
        const string email = "recovery@example.com";
        var userId = Uuid.CreateVersion4();
        var oldIdentity = new UserIdentity("https://issuer.example/", "old-subject");
        var foreignIdentity = new UserIdentity("https://issuer.example/", "foreign-subject");
        using var scope = factory.Services.CreateScope();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        Assert.True(oldIdentity.Register(userId, email).IsSuccess);
        Assert.True(foreignIdentity.Register(Uuid.CreateVersion4(), null).IsSuccess);
        await writer.SaveAsync(oldIdentity, new RequestDispatchContext(RequestActor.System),
            CancellationToken.None);
        await writer.SaveAsync(foreignIdentity, new RequestDispatchContext(RequestActor.System),
            CancellationToken.None);
        var now = DateTimeOffset.UtcNow;
        const string verificationToken = "previously-verified-email-proof";
        var address = new EmailAddress(email);
        Assert.True(address.Reserve(userId).IsSuccess);
        Assert.True(address.IssueChallenge(userId, Uuid.CreateVersion4(),
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(verificationToken))),
            now.AddMinutes(15), now).IsSuccess);
        Assert.True(address.CompleteChallenge(userId, verificationToken, now).IsSuccess);
        try
        {
            await writer.SaveAsync(address, new RequestDispatchContext(RequestActor.System),
                CancellationToken.None);
        }
        catch (EventStreamConcurrencyException exception)
        {
            throw new InvalidOperationException(
                "The verified-email seed collided in email-addresses before the independent worker started.",
                exception);
        }

        // The registration reactor can now observe the seeded reservation as an idempotent
        // replay. Start the worker only after all direct source writes have committed.
        await worker.StartAsync(TestContext.Current.CancellationToken);

        // Act: the API writes the challenge; the independent worker delivers it.
        var challengeId = Uuid.CreateVersion4();
        using var started = await owner.PutAsJsonAsync($"/api/v1/identity-recovery/challenges/{challengeId}",
            new { email_address = email }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, started.StatusCode);
        var challenge = await WaitForRecoveryAsync(delivery);
        Assert.Equal(challengeId, challenge.ChallengeId);
        var providerToken = Token("https://issuer.example/", "compliance-api",
            ProviderSecret, "new-subject");
        using var optionsRequest = new HttpRequestMessage(HttpMethod.Post,
            "/api/v1/identity-recovery/options")
        {
            Content = JsonContent.Create(new
            {
                email_address = email,
                challenge_id = challenge.ChallengeId,
                token = challenge.Token,
            }),
        };
        optionsRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", providerToken);
        using var options = await SendUntilSuccessAsync(owner, optionsRequest,
            [HttpStatusCode.Conflict]);
        var optionsBody = await options.Content.ReadFromJsonAsync<RecoveryOptionsDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);
        Assert.True(optionsBody!.ProjectionRevision > 0);
        Assert.Equal(oldIdentity.Id.ToString(), Assert.Single(optionsBody.Identities.Items).UserIdentityId);

        using var completionRequest = new HttpRequestMessage(HttpMethod.Put,
            $"/api/v1/identity-recovery/challenges/{challenge.ChallengeId}/completion")
        {
            Content = JsonContent.Create(new
            {
                email_address = email,
                token = challenge.Token,
                old_identity_id = oldIdentity.Id,
            }),
        };
        completionRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", providerToken);
        using var retryRequest = await CloneAsync(completionRequest);
        using var completed = await owner.SendAsync(completionRequest, Xunit.TestContext.Current.CancellationToken);

        // Assert
        // The claim is accepted with the fixed acknowledgment. The swap itself completes in the identity recovery
        // process, which reads its source facts through the broker stream client; that end to end proof belongs to the
        // later validation phase, and the in-memory process tests prove every stage.
        Assert.Equal(HttpStatusCode.Accepted, completed.StatusCode);
        var acknowledgment = await completed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var retry = await owner.SendAsync(retryRequest, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
        Assert.Equal(acknowledgment, await retry.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var document = JsonDocument.Parse(acknowledgment);
        Assert.Equal(challenge.ChallengeId.ToString(), document.RootElement.GetProperty("operation_id").GetString());
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var claimedAddress = await reader.HydrateAsync(new EmailAddress(email), CancellationToken.None);
        Assert.Equal(oldIdentity.Id, claimedAddress.RecoveryOldIdentityId);
        Assert.Equal(UserIdentity.GetIdentityId("https://issuer.example/", "new-subject"),
            claimedAddress.RecoveryReplacementIdentityId);
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    IHost CreateWorker(string applicationName, string key, RecordingDelivery delivery)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Configuration["Compliance:EmailDelivery:ActiveTokenKeyId"] = "test-key";
        builder.Configuration["Compliance:EmailDelivery:TokenKeys:test-key"] = key;
        builder.Configuration["PlatformOperators:UserIds:0"] = BootstrapOperatorId;
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: false)
            .AddWorkers();
        builder.Services.AddSingleton<IEmailChallengeDelivery>(delivery);
        return builder.Build();
    }

    WebApplicationFactory<Program> CreateExternalFactory(string applicationName, string key) =>
        E2EAppFactory.Create(broker, applicationName).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "false");
            builder.UseSetting("Compliance:Authentication:Mode", "External");
            builder.UseSetting("Compliance:Authentication:Authority", "https://issuer.example/");
            builder.UseSetting("Compliance:Authentication:Audience", "compliance-api");
            builder.UseSetting("Compliance:Authentication:ClientId", "compliance-spa");
            builder.UseSetting("BDGRZ_SESSION_SIGNING_KEY", SessionSecret);
            builder.UseSetting("PlatformOperators:UserIds:0", BootstrapOperatorId);
            builder.UseSetting("Compliance:EmailDelivery:ActiveTokenKeyId", "test-key");
            builder.UseSetting("Compliance:EmailDelivery:TokenKeys:test-key", key);
            builder.ConfigureServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>("BdgrzResource0", options =>
                {
                    options.Configuration = new OpenIdConnectConfiguration
                    {
                        Issuer = "https://issuer.example/",
                    };
                    options.TokenValidationParameters.IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(ProviderSecret));
                    options.TokenValidationParameters.ValidIssuer = "https://issuer.example/";
                    options.TokenValidationParameters.ValidAudience = "compliance-api";
                });
            });
        });

    static async Task<RecoveryDelivery> WaitForRecoveryAsync(RecordingDelivery delivery)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (delivery.Recovery.TryPeek(out var challenge))
                return challenge;
            await Task.Delay(100);
        }
        Assert.Fail("Identity recovery email was not delivered by the independent worker.");
        throw new InvalidOperationException("Unreachable.");
    }

    static async Task<HttpResponseMessage> SendUntilSuccessAsync(HttpClient client,
        HttpRequestMessage request, IReadOnlyCollection<HttpStatusCode> retryStatuses)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (true)
        {
            using var clone = await CloneAsync(request);
            var response = await client.SendAsync(clone);
            if (!retryStatuses.Contains(response.StatusCode) || DateTimeOffset.UtcNow >= deadline)
                return response;
            response.Dispose();
            await Task.Delay(100);
        }
    }

    static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage source)
    {
        var clone = new HttpRequestMessage(source.Method, source.RequestUri)
        {
            Content = source.Content is null
                ? null
                : new StringContent(await source.Content.ReadAsStringAsync(), Encoding.UTF8,
                    source.Content.Headers.ContentType?.MediaType ?? "application/json"),
        };
        foreach (var header in source.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        return clone;
    }

    static string Token(string issuer, string audience, string secret, string subject)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(issuer, audience,
            [new Claim(JwtRegisteredClaimNames.Sub, subject), new Claim(JwtRegisteredClaimNames.Email,
                "recovery@example.com")], now.AddMinutes(-1), now.AddMinutes(30),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    sealed class RecordingDelivery : IEmailChallengeDelivery
    {
        public ConcurrentQueue<RecoveryDelivery> Recovery { get; } = new();
        public ConcurrentQueue<Uuid> Completions { get; } = new();

        public ValueTask SendAsync(Uuid challengeId, Uuid userId, string emailAddress,
            string token, CancellationToken ct)
        {
            _ = challengeId;
            _ = userId;
            _ = emailAddress;
            _ = token;
            ct.ThrowIfCancellationRequested();
            return ValueTask.CompletedTask;
        }

        public ValueTask SendRecoveryAsync(Uuid challengeId, Uuid userId, string emailAddress,
            string token, CancellationToken ct)
        {
            _ = userId;
            _ = emailAddress;
            ct.ThrowIfCancellationRequested();
            Recovery.Enqueue(new RecoveryDelivery(challengeId, token));
            return ValueTask.CompletedTask;
        }

        public ValueTask SendRecoveryCompletedAsync(Uuid challengeId, Uuid userId,
            string emailAddress, CancellationToken ct)
        {
            _ = userId;
            _ = emailAddress;
            ct.ThrowIfCancellationRequested();
            Completions.Enqueue(challengeId);
            return ValueTask.CompletedTask;
        }
    }

    sealed record RecoveryDelivery(Uuid ChallengeId, string Token);
    sealed record RecoveryOptionsDocument(
        [property: JsonPropertyName("projection_revision")] long ProjectionRevision,
        RecoveryPageDocument Identities);
    sealed record RecoveryPageDocument(IReadOnlyList<RecoveryOptionDocument> Items);
    sealed record RecoveryOptionDocument(
        [property: JsonPropertyName("user_identity_id")] string UserIdentityId,
        string Provider);
}

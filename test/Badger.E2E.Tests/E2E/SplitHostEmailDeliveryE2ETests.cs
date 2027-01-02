using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Badger;
using Cntryl.Portia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class SplitHostEmailDeliveryE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldDeliverSameChallengeGivenWorkerRestartAfterUnacknowledgedSend()
    {
        // Arrange
        var applicationName = $"compliance-email-retry-{Guid.NewGuid():N}";
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var firstDelivery = new RecordingDelivery(pauseAfterSend: true);
        var workerLogs = new CapturingLoggerProvider();
        var apiLogs = new CapturingLoggerProvider();
        using var firstWorker = CreateWorker(applicationName, key, firstDelivery, workerLogs);
        await firstWorker.StartAsync(TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName)
            .WithWebHostBuilder(host =>
            {
                host.UseSetting("Compliance:EmailDelivery:ActiveTokenKeyId", "test-key");
                host.UseSetting("Compliance:EmailDelivery:TokenKeys:test-key", key);
                host.ConfigureLogging(logging => logging.AddProvider(apiLogs));
            });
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
        var email = $"restart-{Guid.NewGuid():N}@example.com";
        var userId = await TenantInvitationTestSupport.LoginAsync(owner, email);
        await WaitForStatusAsync(owner, $"/v1/email-challenges?user_id={userId}&email_address={email}", "not_issued");

        // Act: the first worker hands the message to the provider, then loses its acknowledgment.
        var challengeId = Guid.NewGuid();
        using var issued = await owner.PutAsJsonAsync($"/v1/email-challenges/{challengeId}", new { user_id = userId, email_address = email }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        var firstDeadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < firstDeadline && firstDelivery.Attempts.IsEmpty)
            await Task.Delay(250, TestContext.Current.CancellationToken);
        Assert.False(firstDelivery.Attempts.IsEmpty);
        await firstWorker.StopAsync(TestContext.Current.CancellationToken);
        await WaitForStatusAsync(owner, $"/v1/email-challenges?user_id={userId}&email_address={email}", "pending");
        var retryDelivery = new RecordingDelivery(pauseAfterSend: false);
        using var secondWorker = CreateWorker(applicationName, key, retryDelivery, workerLogs);
        await secondWorker.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await WaitForStatusAsync(owner, $"/v1/email-challenges?user_id={userId}&email_address={email}", "delivered");

            // Assert
            var firstAttempt = Assert.Single(firstDelivery.Attempts.Distinct());
            var secondAttempt = Assert.Single(retryDelivery.Attempts.Distinct());
            Assert.Equal(firstAttempt, secondAttempt);
            // The delivery receipt is process state, not a fact of the address stream: the unacknowledged first
            // attempt was reconciled as unknown before the identical message was sent again.
            var record = await secondWorker.Services.GetRequiredService<IEmailChallengeDeliveryLedger>()
                .ReadAsync(Uuid.Parse(challengeId.ToString(), System.Globalization.CultureInfo.InvariantCulture), CancellationToken.None);
            Assert.NotNull(record);
            Assert.Equal(2, record.Attempts.Count);
            Assert.Equal(EmailChallengeFailureCertainty.Unknown, record.Attempts[0].Outcome);
            Assert.Equal(EmailChallengeDeliveryAttempt.Sent, record.Attempts[1].Outcome);
            await foreach (var fact in secondWorker.Services.GetRequiredService<IEventStore>()
                               .ReadAsync(new EmailAddress(email).Stream, 0, CancellationToken.None))
                Assert.DoesNotContain("Delivery", fact.Event.GetType().Name, StringComparison.Ordinal);
            using var denied = await owner.GetAsync($"/v1/email-challenges?user_id={Guid.NewGuid()}&email_address={email}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            using var status = await owner.GetAsync($"/v1/email-challenges?user_id={userId}&email_address={email}", Xunit.TestContext.Current.CancellationToken);
            var body = await status.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain(email, body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(firstAttempt.Token, body, StringComparison.Ordinal);
            using var completed = await owner.PutAsJsonAsync($"/v1/email-challenges/{challengeId}/verification",
                new { user_id = userId, email_address = email, token = firstAttempt.Token }, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
            var logText = string.Join('\n', workerLogs.Records.Concat(apiLogs.Records)
                .SelectMany(record => new[] { record.Message }.Concat(
                    record.State.Select(item => $"{item.Key}={item.Value}"))));
            Assert.DoesNotContain(email, logText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(firstAttempt.Token, logText, StringComparison.Ordinal);
            Assert.DoesNotContain(key, logText, StringComparison.Ordinal);
            Assert.DoesNotContain("provider-secret", logText, StringComparison.Ordinal);
        }
        finally
        {
            await secondWorker.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    IHost CreateWorker(string applicationName, string key, RecordingDelivery delivery,
        ILoggerProvider logs)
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
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        builder.Services.AddSingleton<IEmailChallengeDelivery>(delivery);
        builder.Logging.AddProvider(logs);
        return builder.Build();
    }

    static async Task WaitForStatusAsync(HttpClient client, string path, string expected)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK &&
                (await response.Content.ReadFromJsonAsync<StatusDocument>())?.DeliveryStatus == expected)
                return;
            await Task.Delay(250);
        }
        Assert.Fail($"Email challenge status did not become {expected}.");
    }

    sealed class RecordingDelivery(bool pauseAfterSend) : IEmailChallengeDelivery
    {
        public ConcurrentQueue<(Uuid ChallengeId, string Token)> Attempts { get; } = new();

        public async ValueTask SendAsync(Uuid challengeId, Uuid userId, string emailAddress,
            string token, CancellationToken ct)
        {
            _ = userId;
            _ = emailAddress;
            ct.ThrowIfCancellationRequested();
            Attempts.Enqueue((challengeId, token));
            if (pauseAfterSend)
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        }

        public ValueTask SendRecoveryAsync(Uuid challengeId, Uuid userId, string emailAddress,
            string token, CancellationToken ct) => SendAsync(challengeId, userId, emailAddress, token, ct);

        public ValueTask SendRecoveryCompletedAsync(Uuid challengeId, Uuid userId,
            string emailAddress, CancellationToken ct)
        {
            _ = challengeId;
            _ = userId;
            _ = emailAddress;
            ct.ThrowIfCancellationRequested();
            return ValueTask.CompletedTask;
        }
    }

    sealed record StatusDocument([property: JsonPropertyName("delivery_status")] string DeliveryStatus);
}

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class EmailVerificationE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldDeliverLaterUserGivenFailedChallengeAndExplicitReissue()
    {
        // Arrange
        var delivery = new RecoveringDelivery();
        await using var factory = E2EAppFactory.Create(broker).WithWebHostBuilder(host =>
            host.ConfigureTestServices(services =>
                services.AddSingleton<IEmailChallengeDelivery>(delivery)));
        using var client = factory.CreateClient();
        var email = $"retry-{Guid.NewGuid():N}@example.com";
        var userId = await TenantInvitationTestSupport.LoginAsync(client, email);
        var reservationDeadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < reservationDeadline)
        {
            using var response = await client.GetAsync($"/v1/user-email-addresses?user_id={userId}&email_address={email}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }

        // Act
        using var issued = await client.PutAsJsonAsync($"/v1/email-challenges/{Guid.NewGuid()}", new { user_id = userId, email_address = email }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        await WaitForDeliveryStatusAsync(client, $"/v1/email-challenges?user_id={userId}&email_address={email}", "failed");
        delivery.AllowSuccess = true;
        using var laterClient = factory.CreateClient();
        var laterEmail = $"later-{Guid.NewGuid():N}@example.com";
        var laterId = await TenantInvitationTestSupport.LoginAsync(laterClient, laterEmail);
        await WaitForDeliveryStatusAsync(laterClient, $"/v1/email-challenges?user_id={laterId}&email_address={laterEmail}", "not_issued");
        using var laterIssued = await laterClient.PutAsJsonAsync($"/v1/email-challenges/{Guid.NewGuid()}", new { user_id = laterId, email_address = laterEmail }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, laterIssued.StatusCode);
        await WaitForDeliveryStatusAsync(laterClient, $"/v1/email-challenges?user_id={laterId}&email_address={laterEmail}", "delivered");
        await WaitForDeliveryStatusAsync(client, $"/v1/email-challenges?user_id={userId}&email_address={email}", "failed");
        using var reissued = await client.PutAsJsonAsync($"/v1/email-challenges/{Guid.NewGuid()}", new { user_id = userId, email_address = email }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, reissued.StatusCode);
        await WaitForDeliveryStatusAsync(client, $"/v1/email-challenges?user_id={userId}&email_address={email}", "delivered");
        var attempts = delivery.Attempts.ToArray();
        var ownerAttempts = attempts.Where(attempt => attempt.EmailAddress == email).ToArray();

        // Assert
        Assert.Equal(2, ownerAttempts.Length);
        Assert.Equal(2, ownerAttempts.Select(attempt => attempt.ChallengeId).Distinct().Count());
        Assert.Single(attempts, attempt => attempt.EmailAddress == laterEmail);
        using var completed = await client.PutAsJsonAsync(
            $"/v1/email-challenges/{ownerAttempts[1].ChallengeId}/verification", new { user_id = userId, email_address = email, token = ownerAttempts[1].Token }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        await WaitForDeliveryStatusAsync(client, $"/v1/email-challenges?user_id={userId}&email_address={email}", "verified");
    }

    static async Task WaitForDeliveryStatusAsync(HttpClient client, string path, string expected)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK &&
                (await response.Content.ReadFromJsonAsync<EmailChallengeStatusDocument>())?
                .DeliveryStatus == expected)
                return;
            await Task.Delay(250);
        }
        Assert.Fail($"Email challenge status did not become {expected}.");
    }

    sealed class RecoveringDelivery : IEmailChallengeDelivery
    {
        volatile bool _allowSuccess;

        public ConcurrentQueue<(Uuid ChallengeId, string EmailAddress, string Token)> Attempts { get; } = new();
        public bool AllowSuccess { get => _allowSuccess; set => _allowSuccess = value; }

        public ValueTask SendAsync(Uuid challengeId, Uuid userId, string emailAddress,
            string token, CancellationToken ct)
        {
            _ = userId;
            ct.ThrowIfCancellationRequested();
            Attempts.Enqueue((challengeId, emailAddress, token));
            if (!AllowSuccess)
                throw new EmailChallengeDeliveryException(EmailChallengeFailureCertainty.DefinitePermanent,
                    "smtp_permanent_rejection");
            return ValueTask.CompletedTask;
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

    [Fact]
    public async Task ShouldRejectReservationGivenAddressOwnedByAnotherUser()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var firstClient = factory.CreateClient();
        using var secondClient = factory.CreateClient();
        var ownedEmail = $"owned-{Guid.NewGuid():N}@example.com";

        // Act
        using var firstLogin = await firstClient.PostAsJsonAsync("/v1/developer-user-sessions",
            new RegistrationDocument(ownedEmail), Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, firstLogin.StatusCode);
        using var firstSession = await firstClient.GetAsync("/auth/session", TestContext.Current.CancellationToken);
        var first = await firstSession.Content.ReadFromJsonAsync<SessionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(first);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        var reserved = false;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await firstClient.GetAsync($"/v1/user-email-addresses?user_id={first.Id}&email_address={ownedEmail}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                reserved = true;
                break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.True(reserved);

        using var secondLogin = await secondClient.PostAsJsonAsync("/v1/developer-user-sessions",
            new RegistrationDocument($"other-{Guid.NewGuid():N}@example.com"), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, secondLogin.StatusCode);
        using var secondSession = await secondClient.GetAsync("/auth/session", TestContext.Current.CancellationToken);
        var second = await secondSession.Content.ReadFromJsonAsync<SessionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(second);

        using var conflict = await secondClient.PutAsJsonAsync(
            $"/v1/users/{second.Id}/email-address-reservations/{Guid.NewGuid()}", new { email_address = ownedEmail, expected_revision = 0 }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task ShouldReserveAndVerifyAddressGivenMockDelivery()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var client = factory.CreateClient();
        var email = $"verify-{Guid.NewGuid():N}@example.com";

        // Act
        using var login = await client.PostAsJsonAsync("/v1/developer-user-sessions",
            new RegistrationDocument(email), Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var session = await client.GetAsync("/auth/session", TestContext.Current.CancellationToken);
        var identity = await session.Content.ReadFromJsonAsync<SessionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(identity);

        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        HttpResponseMessage? get = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            get?.Dispose();
            get = await client.GetAsync($"/v1/user-email-addresses?user_id={identity.Id}&email_address={email}", Xunit.TestContext.Current.CancellationToken);
            if (get.StatusCode == HttpStatusCode.OK)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(get);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var reserved = await get.Content.ReadFromJsonAsync<EmailDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(reserved);
        Assert.False(reserved.Verified);
        get.Dispose();

        using var forbidden = await client.PutAsJsonAsync(
            $"/v1/email-challenges/{Guid.NewGuid()}", new { user_id = Guid.NewGuid(), email_address = email }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var forbiddenList = await client.GetAsync($"/v1/users/{Guid.NewGuid()}/email-addresses", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenList.StatusCode);
        using var forbiddenStatus = await client.GetAsync($"/v1/email-challenges?user_id={Guid.NewGuid()}&email_address={email}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStatus.StatusCode);

        var challengeId = Guid.NewGuid();
        using var issued = await client.PutAsJsonAsync($"/v1/email-challenges/{challengeId}", new { user_id = identity.Id, email_address = email }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        var delivery = factory.Services.GetRequiredService<MockEmailChallengeDelivery>();
        string? token = null;
        var deliveryDeadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deliveryDeadline &&
               !delivery.TryGetLatest(Uuid.Parse(identity.Id, CultureInfo.InvariantCulture),
                   email, out token))
            await Task.Delay(250, TestContext.Current.CancellationToken);
        Assert.NotNull(token);

        using var status = await client.GetAsync($"/v1/email-challenges?user_id={identity.Id}&email_address={email}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        var statusBody = await status.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(token, statusBody, StringComparison.Ordinal);
        Assert.DoesNotContain(email, statusBody, StringComparison.Ordinal);

        using var completed = await client.PutAsJsonAsync($"/v1/email-challenges/{challengeId}/verification", new { user_id = identity.Id, email_address = email, token }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);

        EmailDocument? verified = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/v1/user-email-addresses?user_id={identity.Id}&email_address={email}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                verified = await response.Content.ReadFromJsonAsync<EmailDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (verified?.Verified == true)
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.True(verified?.Verified);
        using var verifiedSession = await client.GetAsync("/auth/session", TestContext.Current.CancellationToken);
        var sessionState = await verifiedSession.Content.ReadFromJsonAsync<VerifiedSessionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.True(sessionState?.EmailAddressVerified);

        var secondEmail = $"second-{Guid.NewGuid():N}@example.com";
        using var reservedSecond = await client.PutAsJsonAsync($"/v1/users/{identity.Id}/email-address-reservations/{Guid.NewGuid()}",
            new { email_address = secondEmail, expected_revision = 0 }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, reservedSecond.StatusCode);
        var secondChallengeId = Guid.NewGuid();
        using var issuedSecond = await client.PutAsJsonAsync($"/v1/email-challenges/{secondChallengeId}", new { user_id = identity.Id, email_address = secondEmail }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, issuedSecond.StatusCode);
        string? secondToken = null;
        var secondDeadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < secondDeadline &&
               !delivery.TryGetLatest(Uuid.Parse(identity.Id, CultureInfo.InvariantCulture),
                   secondEmail, out secondToken))
            await Task.Delay(250, TestContext.Current.CancellationToken);
        Assert.NotNull(secondToken);
        using var completedSecond = await client.PutAsJsonAsync(
            $"/v1/email-challenges/{secondChallengeId}/verification", new { user_id = identity.Id, email_address = secondEmail, token = secondToken }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, completedSecond.StatusCode);

        EmailListDocument? addresses = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/v1/users/{identity.Id}/email-addresses", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                addresses = await response.Content.ReadFromJsonAsync<EmailListDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (addresses?.Items.Count == 2 && addresses.Items.All(item => item.Verified))
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(addresses);
        Assert.Equal(2, addresses.Items.Count);
        Assert.All(addresses.Items, item => Assert.True(item.Verified));
    }

    sealed record RegistrationDocument([property: JsonPropertyName("email_address")] string EmailAddress);
    sealed record SessionDocument(string Id);
    sealed record EmailChallengeStatusDocument(
        [property: JsonPropertyName("delivery_status")] string DeliveryStatus);
    sealed record VerifiedSessionDocument(
        [property: JsonPropertyName("email_address_verified")] bool EmailAddressVerified);
    sealed record EmailDocument(
        [property: JsonPropertyName("user_id")] string UserId,
        [property: JsonPropertyName("email_address")] string EmailAddress,
        bool Verified);
    sealed record EmailListDocument(IReadOnlyList<EmailDocument> Items);
}

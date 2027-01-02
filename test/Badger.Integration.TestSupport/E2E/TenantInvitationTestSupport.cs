using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Badger.Features.UserIdentities.Services;
using Cntryl.Portia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.E2E;

static class TenantInvitationTestSupport
{
    internal static async Task<string> LoginAsync(HttpClient client, string emailAddress)
    {
        using var login = await client.PostAsJsonAsync("/v1/developer-user-sessions",
            new { email_address = emailAddress });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var session = await client.GetAsync("/auth/session");
        var identity = await session.Content.ReadFromJsonAsync<SessionDocument>();
        Assert.NotNull(identity);
        return identity.Id;
    }

    internal static async Task VerifyEmailAsync(WebApplicationFactory<Program> factory, HttpClient client,
        string userId, string emailAddress, MockEmailChallengeDelivery? workerDelivery = null)
    {
        var path = $"/v1/user-email-addresses?user_id={userId}&email_address={Uri.EscapeDataString(emailAddress)}";
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
                break;
            await Task.Delay(250);
        }
        var challengeId = Guid.NewGuid();
        using var issued = await client.PutAsJsonAsync($"/v1/email-challenges/{challengeId}",
            new { user_id = userId, email_address = emailAddress });
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        var delivery = workerDelivery ?? factory.Services.GetRequiredService<MockEmailChallengeDelivery>();
        string? token = null;
        var deliveryDeadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deliveryDeadline &&
               !delivery.TryGetLatest(Uuid.Parse(userId, CultureInfo.InvariantCulture),
                   emailAddress, out token))
            await Task.Delay(250);
        Assert.NotNull(token);
        using var completed = await client.PutAsJsonAsync($"/v1/email-challenges/{challengeId}/verification",
            new { user_id = userId, email_address = emailAddress, token });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK &&
                (await response.Content.ReadFromJsonAsync<EmailDocument>())?.Verified == true)
                return;
            await Task.Delay(250);
        }
        Assert.Fail("The verified address was not projected.");
    }

    sealed record SessionDocument(string Id);
    sealed record EmailDocument(bool Verified);
}

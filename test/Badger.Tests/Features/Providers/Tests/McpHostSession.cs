using Badger.Features.Authentication;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Events;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.Providers.Tests;

/// <summary>The MCP host issues no session of its own, so a test client carries one for a registered identity.</summary>
static class McpHostSession
{
    public static async Task<Uuid> SignInAsync(HttpClient client, IServiceProvider services, string subject)
    {
        var user = Uuid.CreateVersion4();
        var identity = new UserIdentity("test", subject);
        await services.GetRequiredService<IEventStore>().AppendAsync(identity.Stream, 0,
            [DomainEventSeed.Attach(new UserIdentityRegistered(user, "test", subject, null), identity.Id, 1)]);
        var token = services.GetRequiredService<BdgrzSessionTokens>().Issue(identity.Id, user, null, DateTimeOffset.UtcNow);
        client.DefaultRequestHeaders.Add("Cookie", $"bdgrz_session={token}");
        return user;
    }
}

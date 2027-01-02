using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Badger.Tests.Testing;

/// <summary>Admitted member links as plain values and facts, for tests that hold no event store.</summary>
static class PersonLinks
{
    public static PersonMemberLink For(Uuid tenant, Uuid user, long generation = 1) => new(user,
        RbacIds.Member(tenant, user), Uuid.CreateVersion4(), generation, Uuid.CreateVersion4());

    /// <summary>The committed fact that links the user to the person at the given revision.</summary>
    public static PersonLinkedToMember Linked(Uuid tenant, Uuid person, Uuid user, long revision, ActorReference actor,
        DateTimeOffset at)
    {
        var link = For(tenant, user);
        var operation = NativeFacts.Root(new Person(tenant, person), link.LinkId, nameof(LinkPersonToMember), null, at: at);
        return DomainEventSeed.Attach(new PersonLinkedToMember(new PersonHeader(tenant, person, revision,
            new string('a', 64), actor, at), NativeFacts.Ref(), NativeFacts.Ref(), true, operation, NativeFacts.Ref(),
            NativeFacts.Ref(), link), person, (ulong)revision);
    }
}

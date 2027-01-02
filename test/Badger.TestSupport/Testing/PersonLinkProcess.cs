using System.Security.Claims;
using System.Runtime.CompilerServices;
using Badger.Execution.Persistence;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Handlers;
using Badger.Features.Workforce.Readers;
using Badger.Features.Workforce.Services;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Testing;

/// <summary>
///     Links and unlinks a person through the real commands, then sends the follow-up commands the two link
///     reactors send. Each method can also run alone to stop the process part way.
/// </summary>
sealed class PersonLinkProcess(IAggregateReader reader, IAggregateExecutor executor, IDomainEventReader events,
    IImmutableContentStore content, LinkAdministrator administrator)
{
    /// <summary>Links the user to the person, registering the member first when the host has none.</summary>
    public static async Task LinkAsync(IServiceProvider provider, Uuid tenant, Uuid person, Uuid user,
        CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var member = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Member(tenant, user), ct);
        if (!member.IsRegistered)
            await ProgramManagementServices.SeedAsync(provider, new Member(tenant, user), static owner => owner.Register());
        await Open(scope.ServiceProvider, tenant).CompleteLinkAsync(tenant, person, user, ct);
    }

    /// <summary>Unlinks the user from the person and releases the member.</summary>
    public static async Task UnlinkAsync(IServiceProvider provider, Uuid tenant, Uuid person, Uuid user,
        CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var process = Open(scope.ServiceProvider, tenant);
        var command = Uuid.CreateVersion4();
        var unlinked = await process.RequestUnlinkAsync(new UnlinkPersonFromMember(command, tenant, person, user), ct: ct);
        Assert.True(unlinked.IsSuccess, unlinked.Error?.Message);
        var released = await process.ConcludeAsync<PersonUnlinkedFromMember>(tenant, person, command, ct);
        Assert.True(released.IsSuccess, released.Error?.Message);
    }

    /// <summary>Links over a bare event store, for fixtures without a service provider.</summary>
    public static async Task LinkAsync(IEventStore store, Uuid tenant, Uuid person, Uuid user, CancellationToken ct = default)
    {
        await using var provider = Compose(store);
        await LinkAsync(provider, tenant, person, user, ct);
    }

    public static async Task UnlinkAsync(IEventStore store, Uuid tenant, Uuid person, Uuid user, CancellationToken ct = default)
    {
        await using var provider = Compose(store);
        await UnlinkAsync(provider, tenant, person, user, ct);
    }

    static readonly ConditionalWeakTable<IEventStore, IImmutableContentStore> Contents = [];

    /// <summary>Calls over one event store share one content store, as they would in a host.</summary>
    static ServiceProvider Compose(IEventStore store)
    {
        var services = new ServiceCollection();
        services.AddSingleton(store);
        services.AddSingleton<IDomainEventReader>(store);
        services.AddPortia();
        services.AddSingleton(Contents.GetValue(store, static _ => new FitzKvImmutableContentStore(
            new PersistenceKvClient(new InMemoryKvClient()))));
        services.AddPersonNativeFixtures();
        return services.BuildServiceProvider();
    }

    public static PersonLinkProcess Open(IServiceProvider scoped, Uuid tenant, LinkAdministrator? administrator = null) =>
        new(scoped.GetRequiredService<IAggregateReader>(), scoped.GetRequiredService<IAggregateExecutor>(),
            scoped.GetRequiredService<IDomainEventReader>(), scoped.GetRequiredService<IImmutableContentStore>(),
            administrator ?? new LinkAdministrator(tenant));

    public async Task CompleteLinkAsync(Uuid tenant, Uuid person, Uuid user, CancellationToken ct = default)
    {
        var command = Uuid.CreateVersion4();
        var linked = await RequestLinkAsync(new LinkPersonToMember(command, tenant, person, user), ct: ct);
        Assert.True(linked.IsSuccess, linked.Error?.Message);
        var applied = await ApplyAsync(tenant, user, command, ct);
        Assert.True(applied.IsSuccess, applied.Error?.Message);
        var confirmed = await ConcludeAsync<PersonLinkedToMember>(tenant, person, command, ct);
        Assert.True(confirmed.IsSuccess, confirmed.Error?.Message);
    }

    public ValueTask<Result<UnitResult>> RequestLinkAsync(LinkPersonToMember request, ClaimsPrincipal? actor = null,
        CancellationToken ct = default) => new LinkPersonToMemberHandler(Links()).HandleAsync(
            new Cntryl.Portia.RequestContext<LinkPersonToMember>(request,
                new RequestDispatchContext(actor ?? administrator.Actor)), ct);

    public ValueTask<Result<UnitResult>> RequestUnlinkAsync(UnlinkPersonFromMember request, ClaimsPrincipal? actor = null,
        CancellationToken ct = default) => new UnlinkPersonFromMemberHandler(Links()).HandleAsync(
            new Cntryl.Portia.RequestContext<UnlinkPersonFromMember>(request,
                new RequestDispatchContext(actor ?? administrator.Actor)), ct);

    /// <summary>Applies the admission of one link command to the person, as the admission reactor does.</summary>
    public async ValueTask<Result> ApplyAsync(Uuid tenant, Uuid user, Uuid link, CancellationToken ct = default)
    {
        var record = await FindAsync<MemberPersonLinkAdmitted>(new Member(tenant, user).Stream,
            fact => fact.LinkId == link, ct);
        return await ApplyAsync(new ApplyPersonMemberLink(Uuid.CreateVersion5(record.Event.Metadata.EventId,
            nameof(ApplyPersonMemberLink)), tenant, ((MemberPersonLinkAdmitted)record.Event).PersonId,
            NativeFactReference.Of(record.Stream, record.Event), record.ResourceOffset), RequestActor.System, ct);
    }

    public ValueTask<Result> ApplyAsync(ApplyPersonMemberLink request, ClaimsPrincipal actor, CancellationToken ct = default) =>
        new ApplyPersonMemberLinkHandler(reader, Sources(), content, People()).HandleAsync(
            new Cntryl.Portia.RequestContext<ApplyPersonMemberLink>(request, new RequestDispatchContext(actor)), ct);

    /// <summary>Concludes the member from the person fact of one command, as the conclusion reactor does.</summary>
    public async ValueTask<Result> ConcludeAsync<TFact>(Uuid tenant, Uuid person, Uuid command, CancellationToken ct = default)
        where TFact : DomainEvent, Badger.Features.Workforce.Contracts.IPersonNativeFact
    {
        var record = await FindAsync<TFact>(new Person(tenant, person).Stream,
            fact => fact.Operation.LogicalId == command, ct);
        return await ConcludeAsync(new ConcludeMemberPersonLink(Uuid.CreateVersion5(record.Event.Metadata.EventId,
            nameof(ConcludeMemberPersonLink)), tenant, NativeFactReference.Of(record.Stream, record.Event),
            record.ResourceOffset, typeof(TFact) == typeof(PersonUnlinkedFromMember)), RequestActor.System, ct);
    }

    public ValueTask<Result> ConcludeAsync(ConcludeMemberPersonLink request, ClaimsPrincipal actor, CancellationToken ct = default) =>
        new ConcludeMemberPersonLinkHandler(Sources(), content, Links()).HandleAsync(
            new Cntryl.Portia.RequestContext<ConcludeMemberPersonLink>(request, new RequestDispatchContext(actor)), ct);

    public async Task<DomainEventRecord> FindAsync<TFact>(EventStreamAddress stream, Func<TFact, bool> match,
        CancellationToken ct = default) where TFact : DomainEvent
    {
        await foreach (var record in events.ReadAsync(stream, 0, ct))
            if (record.Event is TFact fact && match(fact))
                return record;
        throw new InvalidOperationException($"No matching {typeof(TFact).Name} was committed.");
    }

    PersonMemberLinks Links() => new(new PersonMemberLinkAccess(administrator, administrator, administrator, TimeProvider.System),
        reader, events, People(), new NativeOperationExecutor(reader, executor, content), content, Sources(), TimeProvider.System);

    PersonOperations People() => new(new NativeOperationExecutor(reader, executor, content),
        new PersonReader(reader, events, content), content, TimeProvider.System);

    EventStoreSourceFactResolver Sources() => new(events);
}

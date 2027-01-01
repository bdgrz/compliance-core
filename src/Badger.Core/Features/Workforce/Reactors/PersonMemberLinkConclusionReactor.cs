using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Events;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Reactors;

public sealed partial class PersonMemberLinkConclusionReactor(IRequestBus bus)
    : IReactor,
        IReactorHandler<PersonLinkedToMember>, IReactorHandler<PersonUnlinkedFromMember>
{
    public const string WorkloadName = "PersonMemberLinkConclusionV1";

    public ValueTask<Result> HandleAsync(IReactorContext<PersonLinkedToMember> context, CancellationToken ct) =>
        SendAsync(context, context.Trigger.Header.TenantId, context.Trigger.Header.PersonId, false, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<PersonUnlinkedFromMember> context, CancellationToken ct) =>
        SendAsync(context, context.Trigger.Header.TenantId, context.Trigger.Header.PersonId, true, ct);

    ValueTask<Result> SendAsync<T>(IReactorContext<T> context, Uuid tenant, Uuid person, bool released,
        CancellationToken ct) where T : DomainEvent
    {
        var fact = context.Trigger;
        if (fact.Metadata.IsAudit || !ReferenceEquals(fact, context.Source.Event) ||
            context.Source.Stream != new Person(tenant, person).Stream)
            throw new InvalidOperationException("A member conclusion needs the exact committed Person association fact.");
        return bus.SendAsync(new ConcludeMemberPersonLink(Uuid.CreateVersion5(fact.Metadata.EventId,
            nameof(ConcludeMemberPersonLink)), tenant, NativeFactReference.Of(context.Source.Stream, fact),
            context.Source.ResourceOffset, released), context, ct);
    }
}

using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Commands;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Reactors;

public sealed partial class PersonMemberLinkAdmissionReactor(IRequestBus bus)
    : IReactor, IReactorHandler<MemberPersonLinkAdmitted>
{
    public const string WorkloadName = "PersonMemberLinkAdmissionV1";

    public ValueTask<Result> HandleAsync(IReactorContext<MemberPersonLinkAdmitted> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        if (fact.Metadata.IsAudit || !ReferenceEquals(fact, context.Source.Event) ||
            context.Source.Stream != Member.ForVerification(fact.TenantId, fact.MemberId).Stream)
            throw new InvalidOperationException("A person link needs the exact committed Member admission.");
        return bus.SendAsync(new ApplyPersonMemberLink(Uuid.CreateVersion5(fact.Metadata.EventId,
            nameof(ApplyPersonMemberLink)), fact.TenantId, fact.PersonId, NativeFactReference.Of(context.Source.Stream, fact),
            context.Source.ResourceOffset), context, ct);
    }
}

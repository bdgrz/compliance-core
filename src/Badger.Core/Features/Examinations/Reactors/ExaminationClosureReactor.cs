using Cntryl.Portia;
using Badger.Features.Examinations.Commands;
using Badger.Features.Examinations.Events;
using Badger.Features.Examinations.Models;

namespace Badger.Features.Examinations.Reactors;

/// <summary>Maps each approved committed outcome sign-off to the examination's idempotent close.</summary>
public sealed partial class ExaminationClosureReactor(IRequestBus bus)
    : IReactor,
        IReactorHandler<ExaminationSignedOff>
{
    public const string WorkloadName = "ExaminationClosureV1";
    public ValueTask<Result> HandleAsync(IReactorContext<ExaminationSignedOff> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        if (fact.State.Status != "approved")
            return ValueTask.FromResult(Result.Success);
        var stream = new EventStreamAddress(fact.TenantId.ToString(), "examination-signoffs", fact.SubjectId.ToString());
        if (context.Source.Stream != stream || context.Source.ResourceOffset != 0 ||
            fact.Metadata.AggregateId != fact.SubjectId || fact.Metadata.AggregateVersion != 1)
            throw new InvalidOperationException("An examination close reaction must come from its canonical sign-off stream.");
        return bus.SendAsync(new CloseExamination(fact.TenantId, fact.State.ProgramId,
            fact.State.Content.ExaminationId, new ExaminationClosure(fact.SubjectId,
                fact.Metadata.EventId, fact.State.Content.AuditOutcomeId)), context, ct);
    }
}

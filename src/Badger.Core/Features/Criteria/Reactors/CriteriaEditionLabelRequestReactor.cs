using Badger.Features.Criteria.Aggregates;
using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Events;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Reactors;

/// <summary>Dispatches each committed edition label request to the corresponding label owner.</summary>
public sealed partial class CriteriaEditionLabelRequestReactor(IRequestBus bus)
    : IReactor,
      IReactorHandler<CriteriaEditionDraftRequested>, IReactorHandler<CriteriaInitialLabelRequested>,
      IReactorHandler<CriteriaEditionRenameRequested>
{
    public ValueTask<Result> HandleAsync(IReactorContext<CriteriaEditionDraftRequested> context, CancellationToken ct) =>
        SendAsync(context, context.Trigger.EditionId, context.Trigger.OperationId, context.Trigger.Label, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<CriteriaInitialLabelRequested> context, CancellationToken ct) =>
        SendAsync(context, context.Trigger.EditionId, context.Trigger.OperationId, context.Trigger.Label, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<CriteriaEditionRenameRequested> context, CancellationToken ct) =>
        SendAsync(context, context.Trigger.EditionId, context.Trigger.OperationId, context.Trigger.NewLabel, ct);

    ValueTask<Result> SendAsync<TEvent>(IReactorContext<TEvent> context, Uuid editionId, Uuid operationId,
        string label, CancellationToken ct) where TEvent : DomainEvent
    {
        if (context.Source.Stream != CriteriaEdition.AddressOf(editionId))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "The edition request came from an unexpected source stream.")));

        return bus.SendAsync(new ReserveCriteriaEditionLabel(editionId, operationId, label,
            context.Source.ResourceOffset, context.Trigger.Metadata.EventId), context, ct);
    }
}

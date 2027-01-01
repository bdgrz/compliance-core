using Cntryl.Portia;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Operations.Handlers;

sealed class RejectTypeIIPeriodOpeningHandler(TypeIIRangeReceivers receivers)
    : IRequestHandler<RejectTypeIIPeriodOpening, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<RejectTypeIIPeriodOpening> context,
        CancellationToken ct) => receivers.RejectOpeningAsync(context, context.Request, ct);
}

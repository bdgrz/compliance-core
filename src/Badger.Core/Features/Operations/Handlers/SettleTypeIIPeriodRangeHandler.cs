using Cntryl.Portia;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Operations.Handlers;

sealed class SettleTypeIIPeriodRangeHandler(TypeIIRangeReceivers receivers)
    : IRequestHandler<SettleTypeIIPeriodRange, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<SettleTypeIIPeriodRange> context,
        CancellationToken ct) => receivers.SettleAsync(context, context.Request, ct);
}

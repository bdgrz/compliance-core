using Cntryl.Portia;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Operations.Handlers;

sealed class AcquireTypeIIPeriodRangeHandler(TypeIIRangeReceivers receivers)
    : IRequestHandler<AcquireTypeIIPeriodRange, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<AcquireTypeIIPeriodRange> context,
        CancellationToken ct) => receivers.AcquireAsync(context, context.Request, ct);
}

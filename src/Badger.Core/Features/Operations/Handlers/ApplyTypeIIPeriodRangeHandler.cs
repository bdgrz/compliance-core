using Cntryl.Portia;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Operations.Handlers;

sealed class ApplyTypeIIPeriodRangeHandler(TypeIIRangeReceivers receivers)
    : IRequestHandler<ApplyTypeIIPeriodRange, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ApplyTypeIIPeriodRange> context,
        CancellationToken ct) => receivers.ApplyAsync(context, context.Request, ct);
}

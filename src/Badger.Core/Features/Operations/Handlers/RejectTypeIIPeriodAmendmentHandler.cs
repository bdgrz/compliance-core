using Cntryl.Portia;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Operations.Handlers;

sealed class RejectTypeIIPeriodAmendmentHandler(TypeIIRangeReceivers receivers)
    : IRequestHandler<RejectTypeIIPeriodAmendment, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<RejectTypeIIPeriodAmendment> context,
        CancellationToken ct) => receivers.RejectAmendmentAsync(context, context.Request, ct);
}

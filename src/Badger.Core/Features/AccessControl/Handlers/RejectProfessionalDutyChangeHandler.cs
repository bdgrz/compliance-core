using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;

sealed class RejectProfessionalDutyChangeHandler(ProfessionalDutyChangeReceivers receivers)
    : IRequestHandler<RejectProfessionalDutyChange, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<RejectProfessionalDutyChange> context,
        CancellationToken ct) => receivers.RejectAsync(context, context.Request, ct);
}

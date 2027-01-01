using Cntryl.Portia;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Applications.Handlers;

sealed class ReserveApplicationImportTargetHandler(ApplicationImportReceivers receivers)
    : IRequestHandler<ReserveApplicationImportTarget, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ReserveApplicationImportTarget> context,
        CancellationToken ct) => receivers.ReserveAsync(context, context.Request, ct);
}

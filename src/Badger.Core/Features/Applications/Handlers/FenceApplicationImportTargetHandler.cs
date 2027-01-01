using Cntryl.Portia;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Applications.Handlers;

sealed class FenceApplicationImportTargetHandler(ApplicationImportReceivers receivers)
    : IRequestHandler<FenceApplicationImportTarget, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<FenceApplicationImportTarget> context,
        CancellationToken ct) => receivers.FenceAsync(context, context.Request, ct);
}

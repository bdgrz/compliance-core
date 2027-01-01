using Cntryl.Portia;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Applications.Handlers;

sealed class ReleaseApplicationImportTargetHandler(ApplicationImportReceivers receivers)
    : IRequestHandler<ReleaseApplicationImportTarget, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ReleaseApplicationImportTarget> context,
        CancellationToken ct) => receivers.ReleaseTargetAsync(context, context.Request, ct);
}

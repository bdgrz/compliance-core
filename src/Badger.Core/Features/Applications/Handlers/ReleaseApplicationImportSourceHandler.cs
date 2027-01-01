using Cntryl.Portia;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Applications.Handlers;

sealed class ReleaseApplicationImportSourceHandler(ApplicationImportReceivers receivers)
    : IRequestHandler<ReleaseApplicationImportSource, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ReleaseApplicationImportSource> context,
        CancellationToken ct) => receivers.ReleaseSourceAsync(context, context.Request, ct);
}

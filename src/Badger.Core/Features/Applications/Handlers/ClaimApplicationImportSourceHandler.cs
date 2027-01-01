using Cntryl.Portia;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Applications.Handlers;

sealed class ClaimApplicationImportSourceHandler(ApplicationImportReceivers receivers)
    : IRequestHandler<ClaimApplicationImportSource, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ClaimApplicationImportSource> context,
        CancellationToken ct) => receivers.ClaimAsync(context, context.Request, ct);
}

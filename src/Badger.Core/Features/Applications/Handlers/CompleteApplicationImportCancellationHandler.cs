using Cntryl.Portia;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Applications.Handlers;

sealed class CompleteApplicationImportCancellationHandler(ApplicationImportReceivers receivers)
    : IRequestHandler<CompleteApplicationImportCancellation, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<CompleteApplicationImportCancellation> context, CancellationToken ct) =>
        receivers.CompleteAsync(context, context.Request, ct);
}

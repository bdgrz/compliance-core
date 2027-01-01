using Cntryl.Portia;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Applications.Handlers;

sealed class CommitApplicationImportBatchHandler(ApplicationImportReceivers receivers)
    : IRequestHandler<CommitApplicationImportBatch, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<CommitApplicationImportBatch> context,
        CancellationToken ct) => receivers.CommitAsync(context, context.Request, ct);
}

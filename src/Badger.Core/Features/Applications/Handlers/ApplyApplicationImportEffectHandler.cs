using Cntryl.Portia;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Applications.Handlers;

sealed class ApplyApplicationImportEffectHandler(ApplicationImportReceivers receivers)
    : IRequestHandler<ApplyApplicationImportEffect, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ApplyApplicationImportEffect> context,
        CancellationToken ct) => receivers.ApplyAsync(context, context.Request, ct);
}

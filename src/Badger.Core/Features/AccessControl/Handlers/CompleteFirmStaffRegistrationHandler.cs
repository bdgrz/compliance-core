using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;

sealed class CompleteFirmStaffRegistrationHandler(FirmStaffRegistrationReceivers receivers)
    : IRequestHandler<CompleteFirmStaffRegistration, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<CompleteFirmStaffRegistration> context,
        CancellationToken ct) => receivers.CompleteAsync(context, context.Request, ct);
}

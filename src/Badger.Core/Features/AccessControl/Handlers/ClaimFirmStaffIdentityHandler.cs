using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;

sealed class ClaimFirmStaffIdentityHandler(FirmStaffRegistrationReceivers receivers)
    : IRequestHandler<ClaimFirmStaffIdentity, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ClaimFirmStaffIdentity> context,
        CancellationToken ct) => receivers.ClaimAsync(context, context.Request, ct);
}

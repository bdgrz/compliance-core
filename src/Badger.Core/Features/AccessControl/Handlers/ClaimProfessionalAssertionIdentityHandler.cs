using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;

sealed class ClaimProfessionalAssertionIdentityHandler(ProfessionalDutyChangeReceivers receivers)
    : IRequestHandler<ClaimProfessionalAssertionIdentity, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<ClaimProfessionalAssertionIdentity> context, CancellationToken ct) =>
        receivers.ClaimAsync(context, context.Request, ct);
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;

sealed class RejectServiceEngagementStaffAssignmentHandler(EngagementRejection rejection)
    : IRequestHandler<RejectServiceEngagementStaffAssignment, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<RejectServiceEngagementStaffAssignment> context, CancellationToken ct)
    {
        var command = context.Request;
        return rejection.RejectAsync(command.CommandId, command.OperationId, command.Target, command.Generation,
            command.FailureProof, EngagementIndependenceOperationKind.StaffAssignment,
            nameof(RejectServiceEngagementStaffAssignment), context, ct);
    }
}

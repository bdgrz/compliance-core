using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>Starts the transition when the withdrawal removes an administrators-team assignment (ApplyAdministratorAssignmentWithdrawal).</summary>
public sealed partial class AdministratorAssignmentWithdrawalReactor(ProcessRootReaction process,
    IImmutableContentStore content)
    : IReactor,
      IReactorHandler<TenantManagerWithdrawalAccepted>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TenantManagerWithdrawalAccepted> context, CancellationToken ct)
    {
        await AdministratorTransitionReactions.StartAsync(process, content, context, context.Trigger,
            static kind => kind == AdministratorTransitionKind.RemoveAdministratorsAssignment, "AdministratorAssignmentWithdrawalReactor", ct);
        return Result.Success;
    }
}

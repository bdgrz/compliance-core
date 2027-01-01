using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>Starts the transition when the guard admitted a neutral administrators-team removal (ApplyNeutralAdministratorAssignmentMutation).</summary>
public sealed partial class AdministratorNeutralAssignmentMutationReactor(ProcessRootReaction process,
    IImmutableContentStore content)
    : IReactor,
      IReactorHandler<TenantManagerSourceMutationAdmitted>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TenantManagerSourceMutationAdmitted> context, CancellationToken ct)
    {
        await AdministratorTransitionReactions.StartAsync(process, content, context, context.Trigger,
            static kind => kind == AdministratorTransitionKind.NeutralAssignmentMutation, "AdministratorNeutralAssignmentMutationReactor", ct);
        return Result.Success;
    }
}

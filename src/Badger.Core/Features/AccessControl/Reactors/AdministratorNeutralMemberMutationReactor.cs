using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessReviews.Contracts;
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
/// <summary>Starts the transition when the guard admitted a neutral member mutation (ApplyNeutralMemberSourceMutation).</summary>
public sealed partial class AdministratorNeutralMemberMutationReactor(ProcessRootReaction process,
    IImmutableContentStore content)
    : IReactor,
      IReactorHandler<TenantManagerSourceMutationAdmitted>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TenantManagerSourceMutationAdmitted> context, CancellationToken ct)
    {
        await AdministratorTransitionReactions.StartAsync(process, content, context, context.Trigger,
            static kind => kind == AdministratorTransitionKind.NeutralMemberMutation, "AdministratorNeutralMemberMutationReactor", ct);
        return Result.Success;
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>Starts the transition when the restoration assigns the administrators team (ApplyAdministratorAssignmentRestoration).</summary>
public sealed partial class AdministratorAssignmentRestorationReactor(ProcessRootReaction process,
    IImmutableContentStore content)
    : IReactor,
      IReactorHandler<TenantManagerRestorationAccepted>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TenantManagerRestorationAccepted> context, CancellationToken ct)
    {
        await AdministratorTransitionReactions.StartAsync(process, content, context, context.Trigger,
            static kind => kind is AdministratorTransitionKind.RestoreAdministratorsAssignment or AdministratorTransitionKind.RegisterAdministratorsAssignment, "AdministratorAssignmentRestorationReactor", ct);
        return Result.Success;
    }
}

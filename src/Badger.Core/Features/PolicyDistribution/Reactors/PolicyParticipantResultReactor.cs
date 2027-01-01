using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Events;
namespace Badger.Features.PolicyDistribution.Reactors;
/// <summary>
///     Starts <c>Badger.Features.PolicyDistribution.Processes.IndependentChildMaterialization</c> from a committed participant result admission. The process
///     record, with the single participant target taken from the admission's affected owner, exists before the source
///     checkpoint advances; the sweep resumes it if this reactor stops.
/// </summary>
sealed partial class PolicyParticipantResultReactor(ProcessRootReaction process)
    : IReactor,
        IReactorHandler<PolicyParticipantResultAdmitted>
{
    public const string WorkloadName = "PolicyParticipantResultV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<PolicyParticipantResultAdmitted> context, CancellationToken ct)
    {
        _ = await process.StartAsync(Badger.Features.PolicyDistribution.Processes.IndependentChildMaterialization.ProcessName, context, context.Trigger.Intent,
            [context.Trigger.Operation.AffectedOwner.Resource], $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}

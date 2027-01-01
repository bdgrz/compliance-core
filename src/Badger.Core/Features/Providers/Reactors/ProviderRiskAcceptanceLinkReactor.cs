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
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Events;
namespace Badger.Features.Providers.Reactors;
/// <summary>
///     Starts <c>IndependentChildMaterialization</c> from a committed link admission. The process record, with its
///     frozen intent, exists before the source checkpoint advances; the sweep resumes it if this reactor stops.
/// </summary>
sealed partial class ProviderRiskAcceptanceLinkReactor(ProcessRootReaction process)
    : IReactor,
        IReactorHandler<ProviderCoverageGapRiskAcceptanceAdmitted>
{
    public const string WorkloadName = "ProviderRiskAcceptanceLinkV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ProviderCoverageGapRiskAcceptanceAdmitted> context,
        CancellationToken ct)
    {
        _ = await process.StartAsync(IndependentChildMaterializationProcess.Name, context, context.Trigger.Intent, [],
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}

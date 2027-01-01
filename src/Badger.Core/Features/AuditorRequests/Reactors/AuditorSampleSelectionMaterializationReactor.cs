using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AuditorRequests.Reactors;
/// <summary>
///     Starts <c>IndependentChildMaterialization</c> from a committed sample selection admission. The process record
///     exists before the source checkpoint advances and the sweep resumes it if this reactor stops, so an admitted
///     selection is materialized exactly once, including after its request resolved.
/// </summary>
sealed partial class AuditorSampleSelectionMaterializationReactor(ProcessRootReaction process, IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<AuditorSampleSelectionAdmitted>
{
    public const string WorkloadName = "AuditorSampleSelectionMaterializationV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AuditorSampleSelectionAdmitted> context, CancellationToken ct)
    {
        await AuditorRequestReactorSources.VerifyAsync(sources, content, context, context.Trigger.Owner, ct)
            .ConfigureAwait(false);
        _ = await process.StartAsync(FindingClosureEffects.MaterializationProcessName, context, context.Trigger.Intent,
            [context.Trigger.Operation.LogicalId.ToString()], $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}

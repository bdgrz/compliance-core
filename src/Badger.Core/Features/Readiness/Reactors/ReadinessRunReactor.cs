using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Readiness.Reactors;
/// <summary>
///     Starts <c>ReadinessRunProcess</c> from a committed run admission. The process record exists before the source
///     checkpoint advances and the sweep resumes it if this reactor stops, so an admitted run is always computed and
///     adopted exactly once even when the reactor, a receiver or the process worker crashes in between. The run has no
///     per-target stage.
/// </summary>
sealed partial class ReadinessRunReactor(ProcessRootReaction process)
    : IReactor,
        IReactorHandler<ReadinessAssessmentRequested>
{
    public const string WorkloadName = "ReadinessRunV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ReadinessAssessmentRequested> context, CancellationToken ct)
    {
        _ = await process.StartAsync(ReadinessEffects.RunProcessName, context, context.Trigger.Intent, [],
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}

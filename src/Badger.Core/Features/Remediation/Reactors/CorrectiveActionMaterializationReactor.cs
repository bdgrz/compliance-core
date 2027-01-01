using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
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
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Remediation.Reactors;
/// <summary>
///     Starts <c>IndependentChildMaterialization</c> from a committed corrective action admission. The process record
///     exists before the source checkpoint advances and the sweep resumes it if this reactor stops, so an admission is
///     always materialized exactly once even when the reactor, the receiver or the process worker crashes in between.
/// </summary>
sealed partial class CorrectiveActionMaterializationReactor(ProcessRootReaction process, IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<CorrectiveActionAdmitted>
{
    public const string WorkloadName = "CorrectiveActionMaterializationV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<CorrectiveActionAdmitted> context, CancellationToken ct)
    {
        var sourceVerification = await FindingReactorSources.VerifyAsync(sources, content, context,
            context.Trigger.Owner, ct)
            .ConfigureAwait(false);
        if (!sourceVerification.IsSuccess)
            return sourceVerification;
        _ = await process.StartAsync(FindingClosureEffects.MaterializationProcessName, context, context.Trigger.Intent,
            [context.Trigger.Operation.LogicalId.ToString()], $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}

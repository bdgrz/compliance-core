using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Applications.Reactors;
/// <summary>
///     Starts <c>ApplicationImportExecutionProcess</c> from a committed plan seal. The process record, with the
///     canonical target list of the source and every frozen group, exists before the source checkpoint advances; the
///     sweep resumes it if this reactor stops. A plan that cannot be read yet is transient: no record is created from
///     an unverified plan.
/// </summary>
sealed partial class ImportSourceAdmissionReactor(ProcessRootReaction process,
    IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<ApplicationImportPlanSealed>
{
    public const string WorkloadName = "ImportSourceAdmissionV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ApplicationImportPlanSealed> context, CancellationToken ct)
    {
        await ApplicationImportReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var sealedPlan = context.Trigger;
        var tenant = sealedPlan.TenantId;
        string[] targets;
        try
        {
            var plan = await ApplicationImportContent.ReadAsync<ImportFrozenPlanIntent>(content, tenant,
                sealedPlan.FrozenPlan, ct).ConfigureAwait(false);
            ApplicationImportIntentBindings.Require(plan.Header, sealedPlan.Operation);
            if (plan.BatchId != sealedPlan.BatchId || plan.SourceKey != sealedPlan.SourceKey ||
                plan.SourceNamespace != sealedPlan.SourceNamespace || plan.Rows.Count != sealedPlan.RowCount ||
                plan.TargetGroups.Count != sealedPlan.TargetGroupCount || sealedPlan.PlanSha256 != sealedPlan.FrozenPlan.Sha256)
                throw new ImmutableContentIntegrityException("The complete frozen plan differs from its admitted native batch scope and counts.");
            var groups = await ApplicationImportContent.ReadSelectionAsync<ImportTargetGroupIntent>(content, tenant,
                plan.TargetGroups, ct).ConfigureAwait(false);
            var source = new ApplicationImportSource(tenant, plan.SourceKey, plan.SourceNamespace).Stream;
            targets =
            [
                ApplicationImportEffects.SourceKey(source),
                .. groups.Select(group => ApplicationImportEffects.TargetKey(group.ApplicationId)),
            ];
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen plan cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(ApplicationImportEffects.ProcessName, context, sealedPlan.FrozenPlan, targets,
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}

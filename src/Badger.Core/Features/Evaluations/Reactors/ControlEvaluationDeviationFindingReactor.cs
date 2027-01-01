using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Evaluations.Reactors;
/// <summary>
///     Routes every submitted material evaluation deviation into the shared finding path. It watches the evaluation
///     streams of the tenant and reads the verified submission content of each submitted round, so a deviation is
///     routed from the exact fact that submitted it. The finding id derives from the deviation, so replay and
///     resubmission never duplicate one.
/// </summary>
public sealed partial class ControlEvaluationDeviationFindingReactor(
    IRequestBus bus, IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
      IReactorHandler<ControlEvaluationSubmitted>
{
    public const string WorkloadName = "ControlEvaluationDeviationFindingsV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ControlEvaluationSubmitted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        var sourceVerification = await FindingReactorSources.VerifyAsync(sources, content, context,
            new ControlEvaluation(ev.TenantId, ev.EvaluationId).Stream, ct).ConfigureAwait(false);
        if (!sourceVerification.IsSuccess)
            return sourceVerification;
        EvaluationSubmissionView submission;
        try
        {
            submission = await NativeContent.ReadAsync<EvaluationSubmissionView>(content, ev.TenantId,
                ev.SubmissionContent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The evaluation submission cannot be verified yet: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        foreach (var deviation in submission.Deviations.Where(static deviation =>
                     deviation.Classification == ControlEvaluationStates.Material))
        {
            var reactionOutcome1 = await bus.SendAsync(new RaiseEvaluationDeviationFinding(ev.TenantId,
                ev.ProgramId, Uuid.CreateVersion5(deviation.DeviationId, "finding"), ev.ControlId,
                ev.EvaluationId, deviation.DeviationId), context, ct).ConfigureAwait(false);
            if (!reactionOutcome1.IsSuccess)
                return reactionOutcome1;
        }

        return Result.Success;
    }
}

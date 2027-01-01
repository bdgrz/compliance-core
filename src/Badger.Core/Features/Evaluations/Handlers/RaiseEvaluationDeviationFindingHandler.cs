using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evaluations.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Reactors;
using Badger.Features.Evaluations.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evaluations.Handlers;

/// <summary>
///     Raises the owned finding and corrective action for a submitted material deviation. The
///     control version's owner member (or the evaluator when the owner does not sign in) owns it,
///     due in 30 days at medium severity, matching the occurrence-finding product default.
/// </summary>
public sealed class RaiseEvaluationDeviationFindingHandler(NativeOperationExecutor operations,
    IAggregateReader reader, ControlReader controlSources, IImmutableContentStore content, ControlEvaluationReader evaluations, TimeProvider clock)
    : IRequestHandler<RaiseEvaluationDeviationFinding>
{
    public const string ProcessId = "reactor:" + ControlEvaluationDeviationFindingReactor.WorkloadName;

    public ValueTask<Result> HandleAsync(
        IRequestContext<RaiseEvaluationDeviationFinding> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result> HandleCoreAsync(
        IRequestContext<RaiseEvaluationDeviationFinding> context, CancellationToken ct)
    {
        var request = context.Request;
        var now = clock.GetUtcNow();
        var actor = ActorReference.ForSystemProcess(ProcessId,
            ControlEvaluationDeviationFindingReactor.WorkloadName);
        async ValueTask<Result<RoutedFindingSource>> PrepareSourceAsync(CancellationToken token)
        {
            var evaluation = await evaluations.ReadViewAsync(request.TenantId, request.ProgramId, request.ControlId,
                request.EvaluationId, token).ConfigureAwait(false);
            var deviation = evaluation?.Submissions.SelectMany(static submission => submission.Deviations)
                .LastOrDefault(item => item.DeviationId == request.DeviationId);
            if (evaluation is null || deviation is not { Classification: ControlEvaluationStates.Material } ||
                deviation.FindingId != request.FindingId)
                return Result<RoutedFindingSource>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The submitted material deviation was not found."));
            var control = await controlSources.ReadAsync(request.TenantId, request.ProgramId, request.ControlId, token)
                .ConfigureAwait(false);
            var owner = control.ReadVersions().FirstOrDefault(version =>
                version.VersionId == evaluation.ControlVersionId)?.OwnerMemberId is { } member && member != Uuid.Empty
                ? member
                : evaluation.EvaluatorMemberId;
            return Result<RoutedFindingSource>.Success(new RoutedFindingSource(
                new FindingSource("evaluation_deviation", deviation.DeviationId, request.EvaluationId.ToString(),
                    deviation.Description), "Material control evaluation deviation",
                $"Control {request.ControlId}, evaluation {request.EvaluationId}", owner,
                [new FindingLink("control", request.ControlId.ToString()),
                    new FindingLink("control_evaluation", request.EvaluationId.ToString())], deviation.Description));
        }
        return await RoutedFinding.RaiseFromSourceAsync(operations, reader, content, context,
            "RaiseEvaluationDeviationFinding", request, request.TenantId, request.ProgramId, request.FindingId,
            actor, now, PrepareSourceAsync, ct).ConfigureAwait(false);
    }
}

using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Queries;
using Badger.Features.Evaluations.Readers;
namespace Badger.Features.Evaluations.Handlers;

public sealed class GetControlEvaluationPlanVersionHandler(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content, ControlReader controlSources)
    : IRequestHandler<GetControlEvaluationPlanVersion, ControlEvaluationPlanVersionView>
{
    public ValueTask<Result<ControlEvaluationPlanVersionView>> HandleAsync(
        IRequestContext<GetControlEvaluationPlanVersion> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ControlEvaluationPlanVersionView>> HandleCoreAsync(
        IRequestContext<GetControlEvaluationPlanVersion> context, CancellationToken ct)
    {
        var request = context.Request;
        if (await ControlOperationsSource.LoadControlAsync(controlSources, request.TenantId,
                request.ProgramId, request.ControlId, ct).ConfigureAwait(false) is null)
            return Result<ControlEvaluationPlanVersionView>.Failure(
                ControlOperationsSource.ControlNotFound());
        var versions = await ControlEvaluationPlanReader.ReadAsync(reader, events, content, request.TenantId,
            request.ProgramId, request.ControlId, ct).ConfigureAwait(false);
        return versions.FirstOrDefault(version => version.PlanVersionId == request.PlanVersionId) is { } version
            ? Result<ControlEvaluationPlanVersionView>.Success(version)
            : Result<ControlEvaluationPlanVersionView>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The control evaluation plan version was not found."));
    }
}

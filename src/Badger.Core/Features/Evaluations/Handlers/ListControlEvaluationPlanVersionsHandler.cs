using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Queries;
using Badger.Features.Evaluations.Readers;
namespace Badger.Features.Evaluations.Handlers;

public sealed class ListControlEvaluationPlanVersionsHandler(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content, ControlReader controlSources)
    : IRequestHandler<ListControlEvaluationPlanVersions, Page<ControlEvaluationPlanVersionView>>
{
    public ValueTask<Result<Page<ControlEvaluationPlanVersionView>>> HandleAsync(
        IRequestContext<ListControlEvaluationPlanVersions> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<Page<ControlEvaluationPlanVersionView>>> HandleCoreAsync(
        IRequestContext<ListControlEvaluationPlanVersions> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<ControlEvaluationPlanVersionView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The page limit must be from 1 to 200."));
        if (await ControlOperationsSource.LoadControlAsync(controlSources, request.TenantId,
                request.ProgramId, request.ControlId, ct).ConfigureAwait(false) is null)
            return Result<Page<ControlEvaluationPlanVersionView>>.Failure(
                ControlOperationsSource.ControlNotFound());
        var versions = await ControlEvaluationPlanReader.ReadAsync(reader, events, content, request.TenantId,
            request.ProgramId, request.ControlId, ct).ConfigureAwait(false);
        return ControlActivationSource.Paginate(versions, request.Limit,
            request.Cursor, "control evaluation plan versions");
    }
}

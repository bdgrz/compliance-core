using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Queries;
using Badger.Features.Readiness.Readers;
namespace Badger.Features.Readiness.Handlers;

/// <summary>Lists advisor feedback on one adopted assessment from the gap plan owners.</summary>
public sealed class ListReadinessAnnotationsHandler(ReadinessReader readiness)
    : IRequestHandler<ListReadinessAnnotations, Page<ReadinessAnnotationView>>
{
    public async ValueTask<Result<Page<ReadinessAnnotationView>>> HandleAsync(
        IRequestContext<ListReadinessAnnotations> context, CancellationToken ct)
    {
        var request = context.Request;
        try
        {
            var program = await readiness.ReadProgramAsync(request.TenantId, request.ProgramId, ct).ConfigureAwait(false);
            return await readiness.ReadAnnotationsAsync(request.TenantId, program, request.AssessmentId, ct)
                .ConfigureAwait(false) is { } annotations
                ? ControlActivationSource.Paginate(annotations, request.Limit, request.Cursor, "readiness annotations")
                : Result<Page<ReadinessAnnotationView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The readiness assessment was not found."));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<Page<ReadinessAnnotationView>>.Failure(GetReadinessAssessmentHandler.Unverified(exception));
        }
    }
}

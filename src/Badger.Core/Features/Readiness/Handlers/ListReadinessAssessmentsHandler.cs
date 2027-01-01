using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Queries;
using Badger.Features.Readiness.Readers;
namespace Badger.Features.Readiness.Handlers;

/// <summary>Lists a program's adopted assessments, newest first.</summary>
public sealed class ListReadinessAssessmentsHandler(ReadinessReader readiness)
    : IRequestHandler<ListReadinessAssessments, Page<ReadinessAssessmentSummaryView>>
{
    public async ValueTask<Result<Page<ReadinessAssessmentSummaryView>>> HandleAsync(
        IRequestContext<ListReadinessAssessments> context, CancellationToken ct)
    {
        var request = context.Request;
        try
        {
            var program = await readiness.ReadProgramAsync(request.TenantId, request.ProgramId, ct).ConfigureAwait(false);
            var summaries = await readiness.ReadSummariesAsync(request.TenantId, program, ct).ConfigureAwait(false);
            return ControlActivationSource.Paginate(summaries, request.Limit, request.Cursor, "readiness assessments");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<Page<ReadinessAssessmentSummaryView>>.Failure(GetReadinessAssessmentHandler.Unverified(exception));
        }
    }
}

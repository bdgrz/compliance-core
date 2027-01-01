using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.ControlMappings.Services;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.ControlMappings.Models;
using Badger.Features.ControlMappings.Queries;
namespace Badger.Features.ControlMappings.Handlers;

/// <summary>Lists a program's mappings from the caught-up mapping projection.</summary>
public sealed class ListControlCriterionMappingsHandler(CriteriaCoverageReadConsistency coverage)
    : IRequestHandler<ListControlCriterionMappings, Page<ControlCriterionMappingView>>
{
    public async ValueTask<Result<Page<ControlCriterionMappingView>>> HandleAsync(
        IRequestContext<ListControlCriterionMappings> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Status is not (null or "pending" or "active" or "rejected" or "retired"))
            return Result<Page<ControlCriterionMappingView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "The mapping status filter must be pending, active, rejected, or retired."));
        var projected = await coverage.ReadMappingsAsync(request.TenantId, request.ProgramId, ct)
            .ConfigureAwait(false);
        if (!projected.IsSuccess)
            return Result<Page<ControlCriterionMappingView>>.Failure(projected.Error);
        var items = projected.Value.Where(mapping =>
                (request.ControlId is null || mapping.ControlId == request.ControlId) &&
                (request.EditionId is null || mapping.EditionId == request.EditionId) &&
                (request.Status is null || mapping.Status == request.Status))
            .ToArray();
        return ControlActivationSource.Paginate(items, request.Limit, request.Cursor,
            "control criterion mapping");
    }
}

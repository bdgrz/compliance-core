using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Risks.History;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Queries;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Handlers;

public sealed class ListRiskDraftRevisionsHandler(IRiskDraftHistoryDirectoryReader directory,
    RiskDraftHistoryReadConsistency consistency)
    : IRequestHandler<ListRiskDraftRevisions, Page<RiskDraftRevisionView>>
{
    public async ValueTask<Result<Page<RiskDraftRevisionView>>> HandleAsync(
        IRequestContext<ListRiskDraftRevisions> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.Limit is < 1 or > 200)
                return Result<Page<RiskDraftRevisionView>>.Failure(new RequestError(
                    RequestErrorKind.Validation,
                    "The risk draft revision list limit must be between 1 and 200."));
            var freshness = await consistency.EnsureAsync(request.TenantId, request.ProgramId,
                request.RiskId, request.MinimumRiskRevision, ct).ConfigureAwait(false);
            if (!freshness.IsSuccess)
                return Result<Page<RiskDraftRevisionView>>.Failure(freshness.Error);
            Page<RiskDraftRevisionView> page;
            try
            {
                page = await directory.ListRevisionsAsync(request.TenantId, request.RiskId,
                    request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
            }
            catch (KvDirectoryQueryException)
            {
                return Result<Page<RiskDraftRevisionView>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The risk draft revision cursor is invalid."));
            }
            return page.Items.Any(item => item.TenantId != request.TenantId ||
                                          item.ProgramId != request.ProgramId ||
                                          item.RiskId != request.RiskId)
                ? Result<Page<RiskDraftRevisionView>>.Failure(new RequestError(
                    RequestErrorKind.Conflict,
                    "The risk draft history projection has an invalid scope."))
                : Result<Page<RiskDraftRevisionView>>.Success(page);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<Page<RiskDraftRevisionView>>.Failure(RiskDraftReadFailure.Of(failure));
        }
    }
}

using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Risks.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Queries;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Handlers;

public sealed class GetRiskDraftRevisionHandler(IRiskDraftDirectoryReader directory,
    RiskDraftReadConsistency consistency)
    : IRequestHandler<GetRiskDraftRevision, RiskDraftRevisionView>
{
    public async ValueTask<Result<RiskDraftRevisionView>> HandleAsync(
        IRequestContext<GetRiskDraftRevision> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.Revision < 1)
                return Result<RiskDraftRevisionView>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The risk draft revision must be positive."));
            var freshness = await consistency.GetAsync(request.TenantId, request.ProgramId,
                request.RiskId, request.Revision, ct).ConfigureAwait(false);
            if (!freshness.IsSuccess)
                return Result<RiskDraftRevisionView>.Failure(freshness.Error);
            var revision = await directory.GetRevisionAsync(request.TenantId, request.RiskId,
                request.Revision, ct).ConfigureAwait(false);
            return revision is not null && revision.TenantId == request.TenantId &&
                   revision.ProgramId == request.ProgramId && revision.RiskId == request.RiskId && revision.Revision == request.Revision
                ? Result<RiskDraftRevisionView>.Success(revision)
                : Result<RiskDraftRevisionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The risk draft revision projection is incomplete.", isTransient: true));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<RiskDraftRevisionView>.Failure(RiskDraftReadFailure.Of(failure));
        }
    }
}

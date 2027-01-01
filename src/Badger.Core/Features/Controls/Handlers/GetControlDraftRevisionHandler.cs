using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
using Badger.Features.Controls.Readers;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Controls.Handlers;

public sealed class GetControlDraftRevisionHandler(IControlDraftDirectoryReader directory,
    ControlDraftReadConsistency consistency)
    : IRequestHandler<GetControlDraftRevision, ControlDraftRevisionView>
{
    public async ValueTask<Result<ControlDraftRevisionView>> HandleAsync(
        IRequestContext<GetControlDraftRevision> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Revision < 1)
            return Result<ControlDraftRevisionView>.Failure(new RequestError(
                RequestErrorKind.Validation, "The control draft revision must be positive."));
        var freshness = await consistency.GetAsync(request.TenantId, request.ProgramId,
            request.ControlId, request.Revision, ct).ConfigureAwait(false);
        if (!freshness.IsSuccess)
            return Result<ControlDraftRevisionView>.Failure(freshness.Error);
        try
        {
            var revision = await directory.GetRevisionAsync(request.TenantId, request.ControlId,
                request.Revision, ct).ConfigureAwait(false);
            return revision is not null && revision.TenantId == request.TenantId &&
                   revision.ProgramId == request.ProgramId && revision.ControlId == request.ControlId
                ? Result<ControlDraftRevisionView>.Success(revision)
                : Result<ControlDraftRevisionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The control draft revision projection is incomplete.", isTransient: true));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<ControlDraftRevisionView>.Failure(ControlReadFailure.Of(error));
        }
    }
}

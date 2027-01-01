using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AuditorRequests.Queries;
using Badger.Features.AuditorRequests.Readers;
namespace Badger.Features.AuditorRequests.Handlers;

public sealed class ListRequestResponsesHandler(AuditorRequestReader requests)
    : IRequestHandler<ListRequestResponses, Page<AuditorRequestResponseView>>
{
    public ValueTask<Result<Page<AuditorRequestResponseView>>> HandleAsync(IRequestContext<ListRequestResponses> context,
        CancellationToken ct) => AuditorRequestRead.ClassifyAsync<Page<AuditorRequestResponseView>>(async () =>
        {
            var request = context.Request;
            if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.AuditorRequestId == Uuid.Empty)
                return Result<Page<AuditorRequestResponseView>>.Failure(AuditorRequestRead.InvalidIdentity());
            if (request.Limit is < 1 or > 200)
                return Result<Page<AuditorRequestResponseView>>.Failure(new RequestError(RequestErrorKind.Validation,
                    "Limit must be between 1 and 200."));
            var snapshot = await requests.ReadAsync(request.TenantId, request.ProgramId, request.AuditorRequestId, ct)
                .ConfigureAwait(false);
            if (snapshot.View is null)
                return Result<Page<AuditorRequestResponseView>>.Failure(AuditorRequestRead.Missing());
            var responses = await requests.ReadResponseViewsAsync(request.TenantId, request.ProgramId, request.AuditorRequestId, ct)
                .ConfigureAwait(false);
            if (responses.Any(row => row.TenantId != request.TenantId || row.ProgramId != request.ProgramId ||
                row.AuditorRequestId != request.AuditorRequestId || row.AuditorRequestResponseId == Uuid.Empty || row.SubmittedAt == default) ||
                responses.Select(static row => row.AuditorRequestResponseId).Distinct().Count() != responses.Count)
                return Result<Page<AuditorRequestResponseView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The submitted response source has another or duplicate exact scope."));
            return AuditorRequestResponsePaging.Create(request.TenantId, request.ProgramId, request.AuditorRequestId,
                responses, request.Limit ?? 50, request.Cursor);
        });
}

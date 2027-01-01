using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.History;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Applications.Queries;
using Badger.Features.Applications.Readers;
namespace Badger.Features.Applications.Handlers;

public sealed class ListApplicationRevisionsHandler(IApplicationDirectoryReader directory,
    ApplicationHistoryReadConsistency consistency, RestrictedApplicationVisibility visibility)
    : IRequestHandler<ListApplicationRevisions, Page<ApplicationRevisionView>>
{
    public async ValueTask<Result<Page<ApplicationRevisionView>>> HandleAsync(
        IRequestContext<ListApplicationRevisions> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<ApplicationRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "The application revision list limit must be between 1 and 200."));
        if (request.MinimumApplicationRevision is < 1)
            return Result<Page<ApplicationRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The minimum application revision must be positive."));
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        if (!await visibility.CanReadApplicationAsync(request.TenantId, userId,
                request.ApplicationId, ct).ConfigureAwait(false))
            return Result<Page<ApplicationRevisionView>>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The application was not found."));
        var freshness = await consistency.EnsureAsync(request.TenantId,
                request.ApplicationId, request.MinimumApplicationRevision, ct)
            .ConfigureAwait(false);
        if (!freshness.IsSuccess)
            return Result<Page<ApplicationRevisionView>>.Failure(freshness.Error);
        Page<ApplicationRevisionView>? page;
        try
        {
            page = await directory.ListRevisionsAsync(request.TenantId,
                    request.ApplicationId, request.Limit ?? 50, request.Cursor, ct)
                .ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<ApplicationRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The application revision cursor is invalid."));
        }
        if (page is null || page.Items.Any(item => item.TenantId != request.TenantId ||
                                                   item.ApplicationId != request.ApplicationId))
            return Result<Page<ApplicationRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Conflict, "The application revision projection is incomplete."));
        return Result<Page<ApplicationRevisionView>>.Success(page);
    }
}

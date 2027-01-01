using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Queries;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Programs.Handlers;

public sealed class ListClientServicesHandler(IClientServiceDirectoryReader directory,
    IAccessGrantPermissionAuthorizer access)
    : IRequestHandler<ListClientServices, Page<ClientServiceView>>
{
    public async ValueTask<Result<Page<ClientServiceView>>> HandleAsync(
        IRequestContext<ListClientServices> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<ClientServiceView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "The client service list limit must be between 1 and 200."));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result<Page<ClientServiceView>>.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Client service discovery requires a Bdgrz user identity."));
        var visibility = await access.GetProgramVisibilityAsync(request.TenantId, userId,
                RbacIds.Member(request.TenantId, userId), IProgramReadRequest.ReadPermission, ct)
            .ConfigureAwait(false);

        if (visibility.OrganizationWide)
        {
            try
            {
                var page = await directory.ListAsync(request.TenantId, request.Limit ?? 50,
                    request.Cursor, ct).ConfigureAwait(false);
                return ValidatePage(request.TenantId, page);
            }
            catch (ProgramScopeDirectoryQueryException)
            {
                return CursorError();
            }
        }

        var services = new List<ClientServiceView>();
        var cursor = request.Cursor;
        do
        {
            var remaining = (request.Limit ?? 50) - services.Count;
            Page<ClientServiceView> page;
            try
            {
                page = await directory.ListAsync(request.TenantId, remaining, cursor, ct)
                    .ConfigureAwait(false);
            }
            catch (ProgramScopeDirectoryQueryException)
            {
                return CursorError();
            }
            if (page.Items.Any(item => item.TenantId != request.TenantId))
                return NotFoundError();

            services.AddRange(page.Items.Where(item => item.ProgramId is { } programId &&
                visibility.ProgramIds.Contains(programId)));
            cursor = page.NextCursor;
        } while (services.Count < (request.Limit ?? 50) && cursor is not null);

        return Result<Page<ClientServiceView>>.Success(new Page<ClientServiceView>([.. services], cursor));
    }

    static Result<Page<ClientServiceView>> ValidatePage(Uuid tenantId, Page<ClientServiceView> page) =>
        page.Items.Any(item => item.TenantId != tenantId) ? NotFoundError()
            : Result<Page<ClientServiceView>>.Success(page);

    static Result<Page<ClientServiceView>> CursorError() =>
        Result<Page<ClientServiceView>>.Failure(new RequestError(RequestErrorKind.Validation,
            "The client service cursor is invalid."));

    static Result<Page<ClientServiceView>> NotFoundError() =>
        Result<Page<ClientServiceView>>.Failure(new RequestError(RequestErrorKind.NotFound,
            "The services were not found."));
}

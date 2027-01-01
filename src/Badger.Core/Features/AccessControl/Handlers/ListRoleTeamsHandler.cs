using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class ListRoleTeamsHandler(IRoleTeamDirectoryReader directory)
    : IRequestHandler<ListRoleTeams, Page<RoleTeamView>>
{
    public async ValueTask<Result<Page<RoleTeamView>>> HandleAsync(
        IRequestContext<ListRoleTeams> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<RoleTeamView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The role team list limit must be between 1 and 200."));
        Page<RoleTeamView> page;
        try
        {
            page = await directory.ListAsync(
                request.TenantId,
                request.RoleId,
                request.Limit ?? 50,
                request.Cursor,
                ListRequestNormalization.NormalizeSearch(request.Search),
                ListRequestNormalization.IsDescending(request.Sort),
                ct).ConfigureAwait(false);
        }
        catch (AccessControlDirectoryQueryException)
        {
            return Result<Page<RoleTeamView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The role team cursor is invalid."));
        }
        return page.Items.Any(item => item.RoleId != request.RoleId)
            ? Result<Page<RoleTeamView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The role teams were not found."))
            : Result<Page<RoleTeamView>>.Success(page);
    }
}

using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class GetTeamHandler(ITeamDirectoryReader directory) : IRequestHandler<GetTeam, TeamView>
{
    public async ValueTask<Result<TeamView>> HandleAsync(IRequestContext<GetTeam> context, CancellationToken ct)
    {
        var team = await directory.GetAsync(context.Request.TenantId, context.Request.TeamId, ct);
        return team is null
            ? Result<TeamView>.Failure(new RequestError(RequestErrorKind.NotFound, "The team was not found."))
            : Result<TeamView>.Success(team);
    }
}

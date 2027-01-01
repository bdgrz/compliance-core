using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Contracts;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Queries;
namespace Badger.Features.Responsibilities.Handlers;

public sealed class ListMemberResponsibilitiesHandler(IMemberResponsibilityIndex index,
    TimeProvider clock) : IRequestHandler<ListMemberResponsibilities,
        IReadOnlyList<ResponsibilityAssignmentView>>
{
    public async ValueTask<Result<IReadOnlyList<ResponsibilityAssignmentView>>> HandleAsync(
        IRequestContext<ListMemberResponsibilities> context, CancellationToken ct)
    {
        var assignments = await index.GetAsync(context.Request.TenantId,
            RbacIds.Member(context.Request.TenantId, context.Request.UserId), ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        return Result<IReadOnlyList<ResponsibilityAssignmentView>>.Success(assignments
            .Where(item => item.RevokedAt is null &&
                (item.EffectiveUntil is null || item.EffectiveUntil > now))
            .OrderBy(item => item.Type).ThenBy(item => item.Scope.RecordType, StringComparer.Ordinal)
            .ThenBy(item => item.AssignmentId.ToString(), StringComparer.Ordinal).ToArray());
    }
}

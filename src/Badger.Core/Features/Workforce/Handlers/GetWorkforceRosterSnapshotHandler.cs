using Cntryl.Portia;
using Badger.Features.Workforce.Projections;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
namespace Badger.Features.Workforce.Handlers;

public sealed class GetWorkforceRosterSnapshotHandler(IAggregateReader reader,
    IPermissionAuthorizer permissions)
    : IRequestHandler<GetWorkforceRosterSnapshot, WorkforceRosterSnapshotView>
{
    public ValueTask<Result<WorkforceRosterSnapshotView>> HandleAsync(
        IRequestContext<GetWorkforceRosterSnapshot> context, CancellationToken ct) =>
        WorkforceRosterSnapshotReads.ReadAsync(context, reader, permissions,
            context.Request.TenantId, context.Request.SnapshotId, ct);
}

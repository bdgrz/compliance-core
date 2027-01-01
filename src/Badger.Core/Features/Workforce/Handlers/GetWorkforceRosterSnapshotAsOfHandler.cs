using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Workforce.Projections;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Snapshots.Readers;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
namespace Badger.Features.Workforce.Handlers;

/// <summary>
///     Finds the latest roster snapshot frozen at or before the instant through the snapshot
///     directory, then reads it from its immutable source. A just-frozen snapshot may not be found
///     until the directory projection catches up.
/// </summary>
public sealed class GetWorkforceRosterSnapshotAsOfHandler(
    IPopulationSnapshotDirectoryReader directory, IAggregateReader reader,
    IPermissionAuthorizer permissions)
    : IRequestHandler<GetWorkforceRosterSnapshotAsOf, WorkforceRosterSnapshotView>
{
    public async ValueTask<Result<WorkforceRosterSnapshotView>> HandleAsync(
        IRequestContext<GetWorkforceRosterSnapshotAsOf> context, CancellationToken ct)
    {
        var request = context.Request;
        string? cursor = null;
        do
        {
            var page = await directory.ListAsync(request.TenantId,
                WorkforceRosterSnapshotContent.Kind, 200, cursor, ct).ConfigureAwait(false);
            var match = page.Items.FirstOrDefault(item =>
                item.TenantId == request.TenantId && item.FrozenAt <= request.AsOf);
            if (match is not null)
                return await WorkforceRosterSnapshotReads.ReadAsync(context, reader, permissions,
                    request.TenantId, match.SnapshotId, ct).ConfigureAwait(false);
            cursor = page.NextCursor;
        } while (cursor is not null);
        return Result<WorkforceRosterSnapshotView>.Failure(new RequestError(
            RequestErrorKind.NotFound, "No roster snapshot was frozen at or before that time."));
    }
}

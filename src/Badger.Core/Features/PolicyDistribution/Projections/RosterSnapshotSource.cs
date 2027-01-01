using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Workforce.Projections;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.PolicyDistribution.Projections;

/// <summary>
///     Reads an accepted, integrity-verified frozen workforce roster. Campaigns use only identity,
///     worker type, status, start date, and roster team, so the restricted manager chain stays
///     redacted.
/// </summary>
public static class RosterSnapshotSource
{
    public static async ValueTask<Result<(WorkforceRosterSnapshotView Roster, DateTimeOffset FrozenAt)>>
        ReadAsync(IAggregateReader reader, Uuid tenantId, Uuid snapshotId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var content = await PopulationSnapshotContent.ReadAsync(reader, tenantId, snapshotId,
            WorkforceRosterSnapshotContent.Kind, ct).ConfigureAwait(false);
        if (!content.IsSuccess)
            return Result<(WorkforceRosterSnapshotView, DateTimeOffset)>.Failure(new RequestError(
                content.Error.Kind, content.Error.Kind == RequestErrorKind.NotFound
                    ? "The roster snapshot was not found."
                    : "The stored roster snapshot failed integrity verification."));
        var snapshot = content.Value.Snapshot;
        return Result<(WorkforceRosterSnapshotView, DateTimeOffset)>.Success((
            WorkforceRosterSnapshotContent.ToView(tenantId, snapshot, content.Value.Rows,
                new FieldRedactor(FieldClasses.WorkforceManagerChain, false)),
            snapshot.FrozenAt));
    }
}

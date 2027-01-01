using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Projections;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.Snapshots.Events;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Services;

/// <summary>Resolves the latest intact workforce roster frozen on or before the Type I date.</summary>
public sealed class WorkforceTypeIBaselineSourceContributor(
    IPopulationSnapshotDirectoryReader snapshots, IAggregateReader reader,
    PopulationSnapshotDirectoryReadConsistency consistency)
    : ITypeIBaselineSourceContributor
{
    const int PageSize = 200;
    const string SourceKind = "workforce_roster_snapshot";

    public string Family => "workforce";

    public ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(
        ExaminationEngagementView engagement, CancellationToken ct) =>
        ReadAsync(engagement, new TypeIBaselineSourceReadContext(Uuid.Empty, []), ct);

    public async ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(
        ExaminationEngagementView engagement, TypeIBaselineSourceReadContext context, CancellationToken ct)
    {
        var fence = await consistency.CaptureAsync(engagement.TenantId, ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<TypeIBaselineSourceContribution>.Failure(fence.Error);

        var through = new DateTimeOffset(engagement.PeriodStart.ToDateTime(TimeOnly.MaxValue,
            DateTimeKind.Utc));
        PopulationSnapshotSummary? selected = null;
        string? cursor = null;
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            var page = await snapshots.ListAsync(engagement.TenantId,
                WorkforceRosterSnapshotContent.Kind, PageSize, cursor, ct).ConfigureAwait(false);
            foreach (var item in page.Items)
            {
                if (item.TenantId != engagement.TenantId ||
                    item.Kind != WorkforceRosterSnapshotContent.Kind ||
                    item.SnapshotId == Uuid.Empty)
                    return InvalidDirectory();
                if (item.FrozenAt <= through && (context.RecordedThrough is null ||
                    (await context.RequireReceipts(engagement.TenantId).ReadAsync(new EventStreamAddress(
                        engagement.TenantId.ToString(), "population-snapshots", item.SnapshotId.ToString()), ct)
                        .ConfigureAwait(false)).Includes(fact => fact is PopulationSnapshotFrozen frozen &&
                            frozen.SnapshotId == item.SnapshotId && frozen.ContentSha256 == item.ContentSha256)))
                {
                    selected = item;
                    break;
                }
            }
            if (selected is not null)
                break;
            cursor = page.NextCursor;
            if (cursor is not null && !seenCursors.Add(cursor))
                return InvalidDirectory();
        } while (cursor is not null);

        var sources = new List<TypeIBaselineSourceReference>(1);
        var blockers = new List<string>();
        if (selected is null)
        {
            blockers.Add("No frozen workforce roster snapshot is available on or before the Type I date.");
        }
        else
        {
            var content = await PopulationSnapshotContent.ReadAsync(reader, engagement.TenantId,
                selected.SnapshotId, WorkforceRosterSnapshotContent.Kind, ct).ConfigureAwait(false);
            if (!content.IsSuccess || content.Value.Snapshot.RootSnapshotId != selected.RootSnapshotId ||
                content.Value.Snapshot.AmendsSnapshotId != selected.AmendsSnapshotId ||
                content.Value.Snapshot.RowCount != selected.RowCount ||
                content.Value.Snapshot.ContentSha256 != selected.ContentSha256 ||
                content.Value.Snapshot.FrozenAt != selected.FrozenAt)
            {
                blockers.Add("The selected workforce roster snapshot failed integrity verification.");
            }
            else
            {
                sources.Add(new TypeIBaselineSourceReference(SourceKind, selected.RootSnapshotId,
                    selected.SnapshotId, 1, selected.ContentSha256));
            }
        }

        var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(engagement.TenantId,
            fence.Value, ct).ConfigureAwait(false);
        if (!confirmed.IsSuccess)
            return Result<TypeIBaselineSourceContribution>.Failure(confirmed.Error);

        return Result<TypeIBaselineSourceContribution>.Success(new TypeIBaselineSourceContribution(
            Family, sources.AsReadOnly(), blockers.AsReadOnly(), []));
    }

    static Result<TypeIBaselineSourceContribution> InvalidDirectory() =>
        Result<TypeIBaselineSourceContribution>.Failure(new RequestError(RequestErrorKind.Conflict,
            "The workforce roster snapshot directory returned an invalid or unstable page."));
}

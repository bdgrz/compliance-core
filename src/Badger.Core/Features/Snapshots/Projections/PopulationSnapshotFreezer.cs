using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.Snapshots.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Snapshots.Projections;

/// <summary>
///     Freezes caller-assembled population rows as an immutable snapshot keyed by the request ID,
///     so a retried request replays instead of freezing twice. Consumers own source capture and
///     authorization; this primitive owns identity, lineage, chunked storage, and the manifest
///     commit. A population larger than one storage chunk stores each chunk in its own stream
///     first; the snapshot becomes visible only when its manifest commits, and a retry resumes
///     an interrupted freeze because identical chunks replay.
/// </summary>
public sealed class PopulationSnapshotFreezer(IAggregateReader reader,
    IAggregateExecutor executor, TimeProvider clock)
{
    public async ValueTask<Result<SnapshotRegistration>> FreezeAsync<TRequest>(
        IRequestContext<TRequest> context, Uuid tenantId, string kind,
        IReadOnlyList<PopulationRow> rows, Uuid? amendsSnapshotId, string? amendmentReason,
        ActorReference frozenBy, CancellationToken ct)
        where TRequest : IRequestBase
    {
        if ((amendsSnapshotId is null) != (amendmentReason is null) ||
            (amendmentReason is not null &&
             (string.IsNullOrWhiteSpace(amendmentReason) || amendmentReason.Length > 4000)))
            return Failure(RequestErrorKind.Validation,
                "An amendment requires its predecessor and a reason of at most 4000 characters.");
        var digest = PopulationContentIdentity.Compute(kind, rows);
        if (!digest.IsSuccess)
            return Result<SnapshotRegistration>.Failure(digest.Error);
        var plan = PopulationSnapshotStorage.Plan(kind, rows);
        if (!plan.IsSuccess)
            return Result<SnapshotRegistration>.Failure(plan.Error);

        var snapshotId = context.RequestId;
        var rootSnapshotId = snapshotId;
        if (amendsSnapshotId is { } priorId)
        {
            if (priorId == snapshotId)
                return Failure(RequestErrorKind.Validation,
                    "An amendment cannot name itself as its predecessor.");
            var prior = await reader.HydrateAsync(new PopulationSnapshot(tenantId, priorId), ct)
                .ConfigureAwait(false);
            if (!prior.IsFrozen || prior.Kind != kind)
                return Failure(RequestErrorKind.NotFound, "The prior snapshot was not found.");
            // Creation leaves room for this amendment within the supported lineage depth.
            if (!await PopulationSnapshotLineage.IsBoundedAsync(reader, tenantId, prior,
                    SnapshotAmendmentLineage.MaximumAmendmentLinks - 1, ct).ConfigureAwait(false))
                return Failure(RequestErrorKind.Conflict,
                    "The prior snapshot lineage is invalid or has reached the supported amendment limit.");
            rootSnapshotId = prior.RootSnapshotId;
        }

        var chunks = plan.Value;
        var frozenAt = clock.GetUtcNow();
        if (chunks.Count <= 1 && rows.Count <= PopulationSnapshot.MaximumInlineRows)
            return await executor.ExecuteAsync(new PopulationSnapshot(tenantId, snapshotId),
                snapshot => AggregateOutcome.CommitOnSuccess(snapshot.Freeze(rootSnapshotId,
                    amendsSnapshotId, kind, rows, digest.Value.Sha256, amendmentReason, frozenBy,
                    frozenAt)), context, ct).ConfigureAwait(false);

        foreach (var chunk in chunks)
        {
            IReadOnlyList<PopulationRow> chunkRows =
                [.. PopulationSnapshotStorage.Slice(rows, chunk.Start, chunk.Count)];
            var stored = await executor.ExecuteAsync(
                new PopulationSnapshotChunk(tenantId, snapshotId, chunk.Index),
                storage => AggregateOutcome.CommitOnSuccess(storage.Store(kind, chunkRows,
                    chunk.Sha256)), context, ct).ConfigureAwait(false);
            if (!stored.IsSuccess)
                return Result<SnapshotRegistration>.Failure(stored.Error);
        }
        return await executor.ExecuteAsync(new PopulationSnapshot(tenantId, snapshotId),
            snapshot => AggregateOutcome.CommitOnSuccess(snapshot.FreezeChunked(rootSnapshotId,
                amendsSnapshotId, kind, digest.Value, chunks, amendmentReason, frozenBy, frozenAt)),
            context, ct).ConfigureAwait(false);
    }

    static Result<SnapshotRegistration> Failure(RequestErrorKind kind, string message) =>
        Result<SnapshotRegistration>.Failure(new RequestError(kind, message));
}

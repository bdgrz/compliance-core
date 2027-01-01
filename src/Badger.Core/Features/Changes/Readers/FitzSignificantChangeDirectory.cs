using Cntryl.Fitz;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Changes.Contracts;
using Badger.Features.Changes.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Changes.Aggregates;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Events;
using Badger.Features.Changes.Projections;
using Badger.Features.Changes.Projectors;
using Badger.Features.Exports.Commands;
namespace Badger.Features.Changes.Readers;

sealed class FitzSignificantChangeDirectory(IKvClient client, SignificantChangeReader changes)
    : FitzKvProjectionStore(client, "kv://bdgrz/significant-change-directory/projection-v2", SignificantChangeDirectoryProjector.ProjectorName),
      ISignificantChangeDirectoryReader, ISignificantChangeDirectoryProjection
{
    public async ValueTask ApplyAsync(DomainEvent value, CancellationToken ct = default)
    {
        if (value is not ISignificantChangeFact fact)
            return;
        var h = fact.Header;
        if (h.TenantId != fact.TenantId || h.SignificantChangeId != fact.SubjectId || h.ProgramId == Uuid.Empty ||
            h.Revision != fact.Revision || fact.NativeSequence < 1 || fact.ChangeCount > 0 && fact.ActorMemberId != h.ActorMemberId)
            throw new InvalidOperationException("The significant-change directory source has another authority binding.");
        var next = new SignificantChangeDirectoryEntry(h.TenantId, h.ProgramId, h.SignificantChangeId, fact.NativeSequence, h);
        var summary = ToSummary(h);
        var current = await SignificantChangeDirectorySchema.Details.GetAsync(Transaction, h.SignificantChangeId, ct).ConfigureAwait(false);
        if (current is null)
        {
            if (value is not SignificantChangeRecorded || fact.NativeSequence != 1)
                throw new InvalidOperationException("A change must be created before its later directory facts.");
            await SignificantChangeDirectorySchema.Details.InsertAsync(Transaction, next, ct).ConfigureAwait(false);
            await SignificantChangeDirectorySchema.Summaries.InsertAsync(Transaction, summary, ct).ConfigureAwait(false);
            return;
        }
        if (current.TenantId != h.TenantId || current.ProgramId != h.ProgramId)
            throw new InvalidOperationException("A change cannot change its directory scope.");
        if (fact.NativeSequence < current.NativeSequence)
            return;
        if (fact.NativeSequence == current.NativeSequence)
        {
            if (current != next)
                throw new InvalidOperationException("The change directory has conflicting same-sequence authority.");
            return;
        }
        if (fact.NativeSequence != current.NativeSequence + 1)
            throw new InvalidOperationException("The change directory skipped a native source fact.");
        var priorSummary = await SignificantChangeDirectorySchema.Summaries.GetAsync(Transaction, h.SignificantChangeId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("A projected change has no discovery summary.");
        await SignificantChangeDirectorySchema.Details.ReplaceAsync(Transaction, current, next, ct).ConfigureAwait(false);
        await SignificantChangeDirectorySchema.Summaries.ReplaceAsync(Transaction, priorSummary, summary, ct).ConfigureAwait(false);
    }
    public async ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
        await base.LoadCheckpointAsync(new CheckpointIdentity(SignificantChangeDirectoryProjector.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), SignificantChange.Area)), ct).ConfigureAwait(false);
    public async ValueTask<SignificantChangeView?> GetAsync(Uuid tenantId, Uuid changeId, CancellationToken ct = default)
    {
        SignificantChangeDirectoryEntry? identity;
        await using (var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false))
            identity = await SignificantChangeDirectorySchema.Details.GetAsync(tx, changeId, ct).ConfigureAwait(false);
        return identity is null ? null : (await changes.ReadAsync(tenantId, identity.ProgramId, changeId, ct).ConfigureAwait(false)).View;
    }
    public async ValueTask<Page<SignificantChangeSummaryView>> ListAsync(Uuid tenantId, Uuid programId, int limit, string? cursor, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        return (await SignificantChangeDirectorySchema.Summaries.QueryAsync(tx, SignificantChangeDirectorySchema.ByProgramUpdatedAt.Query()
            .WithPrefix(programId.ToString()).Take(Math.Clamp(limit, 1, 200)).After(cursor), ct).ConfigureAwait(false)).ToPortiaPage();
    }
    static SignificantChangeSummaryView ToSummary(SignificantChangeAuthorityHeader h) =>
        new(h.TenantId, h.ProgramId, h.SignificantChangeId, h.Title, h.Status, h.UpdatedAt);
}

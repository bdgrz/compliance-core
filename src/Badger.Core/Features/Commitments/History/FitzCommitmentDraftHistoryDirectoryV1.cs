using Badger.Features.Commitments.Events;
using System.Globalization;
using Cntryl.Fitz;
using Cntryl.Portia;

using Badger.Features.Exports.Commands;
using Badger.Execution.Persistence;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Handlers;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditorRequests.Reactors;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Changes.Readers;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.History;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Projections;
using Badger.Features.Commitments.Readers;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Handlers;
using Badger.Features.Exports.Models;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.NamedRecords.Aggregates;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Reactors;
using Badger.Features.Policies.Readers;
using Badger.Features.PolicyDistribution.Reactors;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Reactors;
using Badger.Features.Risks.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Readers;
using Badger.Features.SystemDescription.Processes;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Workforce.Handlers;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Commitments.History;

sealed class FitzCommitmentDraftHistoryDirectoryV1(IKvClient client, CommitmentReader commitments)
    : FitzKvProjectionStore(client, "kv://bdgrz/commitment-draft-history-v2/projection", ProjectorName),
        ICommitmentDraftHistoryDirectoryReader, ICommitmentDraftHistoryDirectoryProjection
{
    public const string ProjectorName = "CommitmentDraftHistoryDirectoryV2";
    Uuid? _batchTenantId;
    public new ValueTask<IProjectionBatch> BeginAsync(ProjectionBatchContext context, CancellationToken ct = default) =>
        BeginCommitmentBatchAsync(context, ct);
    ValueTask<IProjectionBatch> IProjectionStore.BeginAsync(ProjectionBatchContext context, CancellationToken ct) =>
        BeginCommitmentBatchAsync(context, ct);
    async ValueTask<IProjectionBatch> BeginCommitmentBatchAsync(ProjectionBatchContext context, CancellationToken ct)
    {
        if (context.Identity.Pattern.Area != CommitmentDraft.Area || context.Identity.Pattern.Resource is not null ||
            !Uuid.TryParse(context.Identity.Pattern.Realm, CultureInfo.InvariantCulture, out var tenant) || tenant == Uuid.Empty)
            throw new InvalidOperationException("A commitment directory batch requires its tenant's exact commitment area.");
        var batch = await base.BeginAsync(context, ct).ConfigureAwait(false);
        _batchTenantId = tenant;
        return batch;
    }

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity(ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "commitment-drafts")), ct);
    public async ValueTask ApplyAsync(DomainEvent value, CancellationToken ct = default)
    {
        if (value is not (CommitmentDraftCreated or CommitmentDraftRevised))
            return;
        var fact = CommitmentDirectoryFacts.Require(value);
        var header = fact.Header;
        if (_batchTenantId != header.TenantId)
            throw new InvalidOperationException("A commitment directory event cannot cross its batch tenant.");
        var row = new CommitmentDirectoryIdentity(header, fact.NativeSequence);
        if (header.Revision > 1)
        {
            var predecessor = await CommitmentDraftHistoryDirectoryV1Schema.Revisions.GetAsync(Transaction,
                CommitmentDraftHistoryDirectoryV1Schema.RevisionKey(header.DraftId, header.Revision - 1), ct).ConfigureAwait(false);
            CommitmentDirectoryFacts.RequireSuccessor(predecessor, fact);
        }
        var existing = await CommitmentDraftHistoryDirectoryV1Schema.Revisions.GetAsync(Transaction,
            CommitmentDraftHistoryDirectoryV1Schema.RevisionKey(header.DraftId, header.Revision), ct).ConfigureAwait(false);
        if (existing is not null && existing != row)
            throw new InvalidOperationException("A commitment revision cannot replace its original immutable source.");
        if (existing is null)
            await CommitmentDraftHistoryDirectoryV1Schema.Revisions.InsertAsync(Transaction, row, ct).ConfigureAwait(false);
    }
    public async ValueTask<CommitmentDraftRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid draftId, long revision,
        CancellationToken ct = default)
    {
        CommitmentDirectoryIdentity? row;
        await using (var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false))
            row = await CommitmentDraftHistoryDirectoryV1Schema.Revisions.GetAsync(tx,
                CommitmentDraftHistoryDirectoryV1Schema.RevisionKey(draftId, revision), ct).ConfigureAwait(false);
        return row is null ? null : await ComposeAsync(tenantId, draftId, row, ct).ConfigureAwait(false);
    }
    public async ValueTask<Page<CommitmentDraftRevisionView>> ListRevisionsAsync(Uuid tenantId, Uuid draftId, int limit,
        string? cursor, CancellationToken ct = default)
    {
        KvDirectoryPage<CommitmentDirectoryIdentity> page;
        await using (var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false))
            page = await CommitmentDraftHistoryDirectoryV1Schema.Revisions.QueryAsync(tx,
                CommitmentDraftHistoryDirectoryV1Schema.ByDraftRevision.Query().WithPrefix(draftId.ToString())
                    .Take(Math.Clamp(limit, 1, 200)).After(cursor), ct).ConfigureAwait(false);
        var values = new List<CommitmentDraftRevisionView>(page.Items.Count);
        foreach (var row in page.Items)
            values.Add(await ComposeAsync(tenantId, draftId, row, ct).ConfigureAwait(false));
        return new([.. values], page.NextCursor);
    }
    async ValueTask<CommitmentDraftRevisionView> ComposeAsync(Uuid tenantId, Uuid draftId,
        CommitmentDirectoryIdentity row, CancellationToken ct)
    {
        if (row.Header.TenantId != tenantId || row.Header.DraftId != draftId)
            throw new ImmutableContentIntegrityException("The commitment history row has another exact scope.");
        var source = await commitments.ReadAsync(tenantId, row.Header.ProgramId, draftId, ct).ConfigureAwait(false);
        return source.FindRevision(row.Header.Revision)
            ?? throw new ImmutableContentUnavailableException("The projected commitment revision is not visible at its native source.");
    }
}

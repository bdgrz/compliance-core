using Cntryl.Fitz;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Projections;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Exports.Commands;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Risks.Readers;

sealed class FitzRiskDraftDirectory(IKvClient client, IImmutableContentStore content, RiskDraftReader sources)
    : RiskDraftProjectionStore(client, content, sources, "kv://bdgrz/risk-draft-directory-v2/projection", ProjectorName),
        IRiskDraftDirectoryReader, IRiskDraftDirectoryProjection
{
    public const string ProjectorName = "RiskDraftDirectoryV2";
    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity(ProjectorName, EventStreamPattern.ForPattern(tenantId.ToString(), RiskDraft.Area)), ct);
    public async ValueTask ApplyAsync(DomainEvent value, CancellationToken ct = default)
    {
        var row = await IdentityAsync(value, ct).ConfigureAwait(false);
        var current = await RiskDraftDirectorySchema.Risks.GetAsync(Transaction, row.Header.RiskId, ct).ConfigureAwait(false);
        if (value is RiskDraftCreated ? current is not null || row.Header.Revision != 1 || row.NativeSequence != 1 :
            value is not RiskDraftRevised || current is null || current.Header.TenantId != row.Header.TenantId ||
            current.Header.ProgramId != row.Header.ProgramId || current.Header.Identifier != row.Header.Identifier ||
            current.Header.Revision + 1 != row.Header.Revision || current.NativeSequence + 1 != row.NativeSequence ||
            current.Source.AggregateVersion >= row.Source.AggregateVersion)
            throw new InvalidOperationException("A risk draft mutation cannot project before its exact predecessor.");
        await ValidateSourceAsync(value, ct).ConfigureAwait(false);
        if (current is null)
            await RiskDraftDirectorySchema.Risks.InsertAsync(Transaction, row, ct).ConfigureAwait(false);
        else
            await RiskDraftDirectorySchema.Risks.ReplaceAsync(Transaction, current, row, ct).ConfigureAwait(false);
        await RiskDraftDirectorySchema.Revisions.InsertAsync(Transaction, row, ct).ConfigureAwait(false);
    }
    public async ValueTask<RiskDraftView?> GetAsync(Uuid tenantId, Uuid riskId, CancellationToken ct = default)
    {
        RiskDraftDirectoryIdentity? row;
        await using (var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false))
            row = await RiskDraftDirectorySchema.Risks.GetAsync(tx, riskId, ct).ConfigureAwait(false);
        if (row is not null && row.Header.RiskId != riskId)
            throw new ImmutableContentIntegrityException("The risk draft row has another requested risk identity.");
        return row is null ? null : RiskDraftFactContent.View(await ReadAsync(tenantId, row, ct).ConfigureAwait(false));
    }
    public async ValueTask<Page<RiskDraftView>> ListProgramAsync(Uuid tenantId, Uuid programId, int limit, string? cursor, CancellationToken ct = default)
    {
        KvDirectoryPage<RiskDraftDirectoryIdentity> page;
        await using (var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false))
            page = await RiskDraftDirectorySchema.Risks.QueryAsync(tx, RiskDraftDirectorySchema.ByProgramIdentifier.Query()
                .WithPrefix(programId.ToString()).Take(Math.Clamp(limit, 1, 200)).After(cursor), ct).ConfigureAwait(false);
        var values = new List<RiskDraftView>(page.Items.Count);
        foreach (var row in page.Items)
        {
            if (row.Header.ProgramId != programId)
                throw new ImmutableContentIntegrityException("The risk draft list has another program scope.");
            values.Add(RiskDraftFactContent.View(await ReadAsync(tenantId, row, ct).ConfigureAwait(false)));
        }
        return new([.. values], page.NextCursor);
    }
    public async ValueTask<RiskDraftRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid riskId, long revision, CancellationToken ct = default)
    {
        RiskDraftDirectoryIdentity? row;
        await using (var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false))
            row = await RiskDraftDirectorySchema.Revisions.GetAsync(tx, RiskDraftDirectorySchema.RevisionKey(riskId, revision), ct).ConfigureAwait(false);
        if (row is not null && (row.Header.RiskId != riskId || row.Header.Revision != revision))
            throw new ImmutableContentIntegrityException("The risk draft revision row has another requested risk identity or revision.");
        return row is null ? null : await ReadAsync(tenantId, row, ct).ConfigureAwait(false);
    }
}

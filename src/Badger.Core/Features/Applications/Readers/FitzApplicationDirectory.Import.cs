using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Projections;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Readers;

sealed partial class FitzApplicationDirectory
{
    Uuid? _batchTenantId;

    public new ValueTask<IProjectionBatch> BeginAsync(ProjectionBatchContext context, CancellationToken ct = default) =>
        BeginApplicationBatchAsync(context, ct);

    ValueTask<IProjectionBatch> IProjectionStore.BeginAsync(ProjectionBatchContext context, CancellationToken ct) =>
        BeginApplicationBatchAsync(context, ct);

    async ValueTask<IProjectionBatch> BeginApplicationBatchAsync(ProjectionBatchContext context, CancellationToken ct)
    {
        if (context.Identity.Pattern.Resource is not null ||
            !Uuid.TryParse(context.Identity.Pattern.Realm, null, out var tenantId) || tenantId == Uuid.Empty)
            throw new InvalidOperationException("An application projection batch requires its tenant realm.");
        var batch = await base.BeginAsync(context, ct).ConfigureAwait(false);
        _batchTenantId = tenantId;
        return batch;
    }

    public async ValueTask ApplyCommittedImportAsync(ApplicationImportCommitted marker, ImportFrozenPlanIntent plan,
        IReadOnlyList<ApplicationImportPlannedRow> rows, IReadOnlyList<ApplicationImportEffectProof> proofs,
        CancellationToken ct = default)
    {
        if (marker.TenantId != _batchTenantId || marker.BatchId != plan.BatchId ||
            marker.SourceKey != plan.SourceKey || marker.SourceNamespace != plan.SourceNamespace ||
            marker.PlanSha256 != marker.Intent.Sha256 || marker.FrozenRows != plan.Rows.Content ||
            proofs.Count != rows.Count || plan.Rows.Count != rows.Count ||
            rows.Any(row => proofs.Count(proof => proof.RowId == row.RowId &&
                proof.ApplicationId == row.ApplicationId) != 1))
            throw new InvalidOperationException("The import projection requires its complete committed frozen plan.");
        foreach (var row in rows)
        {
            if (row.Decision == "link_existing")
            {
                var linked = await RequireApplicationAsync(row.ApplicationId, ct).ConfigureAwait(false);
                if (linked.TenantId != marker.TenantId || linked.Revision != row.ExpectedApplicationRevision ||
                    linked.Lifecycle != "active")
                    throw new InvalidOperationException("The linked import target differs from its frozen governed revision.");
                continue;
            }
            if (row.Decision == "retire")
            {
                var retiring = await RequireApplicationAsync(row.ApplicationId, ct).ConfigureAwait(false);
                if (retiring.TenantId != marker.TenantId || retiring.Revision != row.ExpectedApplicationRevision ||
                    retiring.Lifecycle != "active" || string.IsNullOrWhiteSpace(row.RetirementReason))
                    throw new InvalidOperationException("The retirement import target differs from its frozen governed revision.");
                var retired = retiring with
                {
                    Revision = checked(retiring.Revision + 1),
                    LastChangedByMemberId = plan.ApproverMemberId,
                    LastChangedByDisplay = plan.ApproverDisplay,
                    LastChangedAt = marker.CommittedAt,
                    LastChangedBy = ActorReference.ForMember(plan.ApproverMemberId,
                        plan.ApproverDisplay),
                    Lifecycle = "retired",
                    Retirement = new RetirementView(marker.CommittedAt, row.RetirementReason, null),
                };
                await ApplicationDirectorySchema.Applications.ReplaceAsync(Transaction, retiring,
                    retired, ct).ConfigureAwait(false);
                await InsertRevisionAsync(retired, "retired", null, ct).ConfigureAwait(false);
                continue;
            }
            if (row.Decision != "create_new")
                throw new InvalidOperationException("The import projection has an unsupported row decision.");
            var view = new ApplicationView(marker.TenantId, row.ApplicationId, 1, row.Name.Trim(),
                row.Purpose.Trim(), NormalizeImportOwner(row.OwnerReference), "import", row.SourceRecordId,
                false, Gaps(row.OwnerReference, null, false, null, null), plan.ApproverMemberId,
                plan.ApproverDisplay, marker.CommittedAt)
            {
                LastChangedBy = ActorReference.ForMember(plan.ApproverMemberId, plan.ApproverDisplay),
            };
            await ApplicationDirectorySchema.Applications.InsertAsync(Transaction, view, ct).ConfigureAwait(false);
            await InsertRevisionAsync(view, "imported", null, ct).ConfigureAwait(false);
        }
        var epoch = await ApplicationDirectorySchema.ImportEpoch.GetAsync(Transaction, "imports", ct).ConfigureAwait(false);
        var next = new ApplicationImportVisibilityEpoch(checked((epoch?.Revision ?? 0) + 1));
        if (epoch is null)
            await ApplicationDirectorySchema.ImportEpoch.InsertAsync(Transaction, next, ct).ConfigureAwait(false);
        else
            await ApplicationDirectorySchema.ImportEpoch.ReplaceAsync(Transaction, epoch, next, ct).ConfigureAwait(false);
    }

    static string? NormalizeImportOwner(string? owner) => string.IsNullOrWhiteSpace(owner) ? null : owner.Trim();
}

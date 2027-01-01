using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Applications.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Applications.Services;

/// <summary>
///     Freezes the complete plan of a batch as immutable content: the rows, every canonical target group (each also
///     as its own content, so a receiver carries exactly the intent of its group), the source claims it was frozen
///     against, and the intent that references them all. Group content ids derive from the plan's content id, so a
///     receiver that rewrites a group reads the same reference.
/// </summary>
static class ApplicationImportPlanWriter
{
    public static Uuid GroupContentId(Uuid planContentId, Uuid applicationId) =>
        Uuid.CreateVersion5(planContentId, $"import-target-group:{applicationId}");

    /// <summary>The reference of the stand-alone content of one group of a sealed plan.</summary>
    public static Task<ImmutableContentRef> GroupRefAsync(IImmutableContentStore content, Uuid tenantId,
        ImmutableContentRef plan, ImportTargetGroupIntent group, CancellationToken ct) =>
        content.WriteJsonAsync(ApplicationImportContent.Realm(tenantId), GroupContentId(plan.ContentId, group.ApplicationId),
            ImportTargetGroupIntent.Schema, group, ct);

    public static async Task<ImportTargetGroupIntent> FreezeGroupAsync(IImmutableContentStore content, Uuid tenantId,
        Uuid batchId, ApplicationImportTargetDraft draft, CancellationToken ct)
    {
        var rows = await ApplicationImportContent.WriteSelectionAsync(content, tenantId, "import-planned-row.v1",
            draft.Rows, SelectionOrder.Authored, ct).ConfigureAwait(false);
        var candidate = await ApplicationImportContent.WriteAsync(content, tenantId,
            ApplicationImportCandidateContent.Schema, draft.Candidate, ct).ConfigureAwait(false);
        var proofs = await ApplicationImportContent.WriteSelectionAsync(content, tenantId,
            ApplicationImportRetirementProof.ItemSchema, draft.RetirementProofs, SelectionOrder.CanonicalKey, ct)
            .ConfigureAwait(false);
        return new ImportTargetGroupIntent(batchId, draft.ApplicationId, draft.InitialRevision, rows, candidate,
            draft.Candidate.Revision, proofs);
    }

    /// <summary>Writes every manifest and then the plan itself under a content id chosen up front.</summary>
    public static async Task<(ImmutableContentRef Plan, ImportFrozenPlanIntent Intent,
        IReadOnlyList<ImportTargetGroupIntent> Groups)> FreezeAsync(IImmutableContentStore content, Uuid tenantId,
        Uuid batchId, DurableIntentHeader header, ApplicationImportBatch batch, ApplicationImportSourceView source,
        IReadOnlyList<ApplicationImportPlannedRow> rows, IReadOnlyList<ApplicationImportTargetDraft> drafts,
        Uuid approverMemberId, string approverDisplay, AuthoritativeReadCut cut, CancellationToken ct)
    {
        var groups = new List<ImportTargetGroupIntent>(drafts.Count);
        foreach (var draft in drafts)
            groups.Add(await FreezeGroupAsync(content, tenantId, batchId, draft, ct).ConfigureAwait(false));
        var rowManifest = await ApplicationImportContent.WriteSelectionAsync(content, tenantId, "import-planned-row.v1",
            rows, SelectionOrder.Authored, ct).ConfigureAwait(false);
        var groupManifest = await ApplicationImportContent.WriteSelectionAsync<ImportTargetGroupIntent>(content,
            tenantId, ImportTargetGroupIntent.Schema, groups, SelectionOrder.CanonicalKey, ct).ConfigureAwait(false);
        var claimManifest = await ApplicationImportContent.WriteSelectionAsync(content, tenantId,
            ApplicationImportSourceClaimRecord.ItemSchema, source.Claims, SelectionOrder.CanonicalKey, ct)
            .ConfigureAwait(false);
        var intent = new ImportFrozenPlanIntent(header, batchId, batch.SourceKey!, batch.SourceNamespace!,
            batch.Coverage!, batch.ContentDigest!, batch.SubmitterMemberId, approverMemberId, rowManifest,
            groupManifest, claimManifest, batch.HasCurrentProposal ? ProposalRef(batch) : null, cut,
            batch.SubmitterDisplay!, approverDisplay, source.Source.Revision);
        var planId = Uuid.CreateVersion4();
        // Group contents are rewritten under ids derived from the plan so a receiver reads the same reference.
        var planRef = await content.WriteJsonAsync(ApplicationImportContent.Realm(tenantId), planId,
            ImportFrozenPlanIntent.Schema, intent, ct).ConfigureAwait(false);
        foreach (var group in groups)
            _ = await GroupRefAsync(content, tenantId, planRef, group, ct).ConfigureAwait(false);
        return (planRef, intent, groups.AsReadOnly());
    }

    static ImmutableContentRef? ProposalRef(ApplicationImportBatch batch) => batch.Proposal?.Proposal;
}

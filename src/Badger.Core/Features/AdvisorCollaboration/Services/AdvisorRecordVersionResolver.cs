using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Evidence.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Controls.Readers;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Policies.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Readers;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Services;

/// <summary>Checks the exact source version and program scope before a handoff can include it.</summary>
sealed class AdvisorRecordVersionResolver(IAggregateReader aggregates, ControlReader controlSources, PolicyReader policySources,
    EvidenceArtifactMetadataRead evidenceMetadata, EvidenceSupportTargetSource evidenceTargets,
    IBoundaryDirectoryReader boundaries, ReadinessReader readiness)
    : IAdvisorRecordVersionResolver
{
    public ValueTask<Result> RequireCurrentAsync(Uuid tenantId, Uuid programId,
        IReadOnlyList<AdvisorRecordVersion> selection, CancellationToken ct = default) =>
        ControlSourceFailures.ClassifyAsync(() => RequireCurrentCoreAsync(tenantId, programId, selection, true, ct));

    public ValueTask<Result> RequireRetainedAsync(Uuid tenantId, Uuid programId,
        IReadOnlyList<AdvisorRecordVersion> selection, CancellationToken ct = default) =>
        ControlSourceFailures.ClassifyAsync(() => RequireCurrentCoreAsync(tenantId, programId, selection, false, ct));

    async ValueTask<Result> RequireCurrentCoreAsync(Uuid tenantId, Uuid programId,
        IReadOnlyList<AdvisorRecordVersion> selection, bool requireActiveSupport, CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || programId == Uuid.Empty ||
            selection is not { Count: > 0 and <= AdvisorHandoff.MaximumSelectionCount } ||
            selection.Any(static item => item is null || !item.IsSupported) ||
            selection.Select(static item => (item.SourceFamily, item.RecordId, item.EntryId))
                .Distinct().Count() != selection.Count)
            return InvalidSelection();

        foreach (var selected in selection)
        {
            var current = selected.SourceKind switch
            {
                AdvisorRecordVersion.ControlDraftKind => await RequireControlDraftAsync(tenantId,
                    programId, selected, ct).ConfigureAwait(false),
                AdvisorRecordVersion.ControlVersionKind => await RequireControlVersionAsync(tenantId,
                    programId, selected, ct).ConfigureAwait(false),
                AdvisorRecordVersion.PolicyDraftKind => await RequirePolicyDraftAsync(tenantId,
                    programId, selected, ct).ConfigureAwait(false),
                AdvisorRecordVersion.PolicyVersionKind => await RequirePolicyVersionAsync(tenantId,
                    programId, selected, ct).ConfigureAwait(false),
                AdvisorRecordVersion.EvidenceArtifactKind => await RequireEvidenceAsync(tenantId,
                    programId, selected, requireActiveSupport, ct).ConfigureAwait(false),
                AdvisorRecordVersion.ReadinessGapKind => await RequireReadinessGapAsync(tenantId,
                    programId, selected, ct).ConfigureAwait(false),
                AdvisorRecordVersion.BoundaryQuestionKind => await RequireBoundaryQuestionAsync(
                    tenantId, programId, selected, ct).ConfigureAwait(false),
                _ => InvalidSelection(),
            };
            if (!current.IsSuccess)
                return current;
        }
        return Result.Success;
    }

    async ValueTask<Result> RequireControlDraftAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, CancellationToken ct)
    {
        var control = await controlSources.ReadAsync(tenantId, programId, selected.RecordId, ct)
            .ConfigureAwait(false);
        if (!control.IsVisible || control.ProgramId != programId)
            return Missing();
        return control.HasOpenDraft && control.DraftVersionId == selected.VersionId &&
               control.Revision == selected.Revision
            ? Result.Success
            : Stale();
    }

    async ValueTask<Result> RequireControlVersionAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, CancellationToken ct)
    {
        var control = await controlSources.ReadAsync(tenantId, programId, selected.RecordId, ct)
            .ConfigureAwait(false);
        if (!control.IsVisible || control.ProgramId != programId)
            return Missing();
        return control.ApprovedVersion is { Status: "approved" } current && !control.IsRetired &&
               current.TenantId == tenantId && current.ProgramId == programId &&
               current.VersionId == selected.VersionId && current.Revision == selected.Revision
            ? Result.Success
            : Stale();
    }



    ValueTask<Result> RequirePolicyDraftAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, CancellationToken ct) =>
        PolicySourceFailures.ClassifyAsync(() => RequirePolicyDraftCoreAsync(tenantId, programId, selected, ct));

    async ValueTask<Result> RequirePolicyDraftCoreAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, CancellationToken ct)
    {
        var policy = await policySources.ReadAsync(tenantId, programId, selected.RecordId, ct)
            .ConfigureAwait(false);
        if (!policy.IsVisible || policy.ProgramId != programId)
            return Missing();
        return policy.DraftContent is not null && policy.Revision == selected.Revision
            ? Result.Success
            : Stale();
    }



    ValueTask<Result> RequirePolicyVersionAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, CancellationToken ct) =>
        PolicySourceFailures.ClassifyAsync(() => RequirePolicyVersionCoreAsync(tenantId, programId, selected, ct));

    async ValueTask<Result> RequirePolicyVersionCoreAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, CancellationToken ct)
    {
        var policy = await policySources.ReadAsync(tenantId, programId, selected.RecordId, ct)
            .ConfigureAwait(false);
        if (!policy.IsVisible || policy.ProgramId != programId)
            return Missing();
        return policy.CurrentVersion is { Status: "approved" } current && !policy.IsRetired &&
               current.TenantId == tenantId && current.ProgramId == programId &&
               current.Version == selected.VersionNumber && current.Revision == selected.Revision
            ? Result.Success
            : Stale();
    }

    async ValueTask<Result> RequireEvidenceAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, bool requireActiveSupport, CancellationToken ct)
    {
        var support = await aggregates.HydrateAsync(EvidenceSupport.ForVerification(tenantId,
            selected.EvidenceSupportId!.Value), ct).ConfigureAwait(false);
        if (support.Current is not { } link || link.TenantId != tenantId ||
            link.ProgramId != programId || link.SubjectId != selected.EvidenceSupportId ||
            link.ArtifactId != selected.RecordId)
            return Missing();
        if (requireActiveSupport && !support.IsActive)
            return Stale();

        var request = new LinkEvidenceSupport(selected.EvidenceSupportId!.Value, tenantId, programId, link.ArtifactId,
            link.SupportedRecordType!, link.SupportedRecordId, link.SupportedRecordRevision,
            link.PeriodStart, link.PeriodEnd, link.Purpose!, link.SufficiencyRationale!, 0);
        if (EvidenceSupport.IdFor(request) != selected.EvidenceSupportId)
            return Missing();
        if (link.ArtifactRevision != selected.Revision ||
            link.ArtifactRevision <= 0 || link.ArtifactContentSha256 != selected.ContentSha256)
            return Stale();

        var exactTarget = await evidenceTargets.RequireExactAsync(request, ct).ConfigureAwait(false);
        if (!exactTarget.IsSuccess)
            return exactTarget;

        var metadata = await evidenceMetadata.GetAsync(tenantId, selected.RecordId, ct)
            .ConfigureAwait(false);
        if (!metadata.IsSuccess)
            return metadata.Error.Kind == RequestErrorKind.NotFound
                ? Missing()
                : Result.Failure(metadata.Error);
        if (metadata.Value.State != EvidenceArtifactStates.Available ||
            metadata.Value.Content is null || selected.SourcePosition != (ulong)link.ArtifactRevision ||
            metadata.Value.SourcePosition < selected.SourcePosition ||
            metadata.Value.ContentSha256 != selected.ContentSha256)
            return Stale();
        return await evidenceMetadata.CheckAsync(metadata.Value, ct).ConfigureAwait(false);
    }

    async ValueTask<Result> RequireReadinessGapAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, CancellationToken ct)
    {
        ReadinessAssessmentView? assessment;
        try
        {
            if (await readiness.GetLatestAssessmentIdAsync(tenantId, programId, ct).ConfigureAwait(false) !=
                selected.AssessmentId)
                return Stale();
            assessment = await readiness.ReadViewAsync(tenantId, programId, selected.AssessmentId!.Value, ct)
                .ConfigureAwait(false);
        }
        catch (Badger.Features.Content.Services.ImmutableContentIntegrityException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The readiness content cannot be verified yet: {exception.Message}", true));
        }

        if (assessment is null || assessment.TenantId != tenantId ||
            assessment.ProgramId != programId)
            return Missing();
        return assessment.InputFingerprint == selected.InputFingerprint &&
               assessment.Gaps.Any(gap => gap.GapId == selected.RecordId)
            ? Result.Success
            : Stale();
    }

    async ValueTask<Result> RequireBoundaryQuestionAsync(Uuid tenantId, Uuid programId,
        AdvisorRecordVersion selected, CancellationToken ct)
    {
        var boundary = await boundaries.GetAsync(tenantId, selected.RecordId, ct)
            .ConfigureAwait(false);
        if (boundary is null || boundary.TenantId != tenantId ||
            boundary.BoundaryId != selected.RecordId || boundary.ProgramId != programId)
            return Missing();

        var selectedVersion = boundary.Draft is { } draft &&
                              draft.VersionId == selected.VersionId &&
                              draft.Revision == selected.Revision
            ? draft
            : boundary.LatestApprovedVersion is { Status: "approved" } approved &&
              approved.VersionId == selected.VersionId && approved.Revision == selected.Revision
                ? approved
                : null;
        if (selectedVersion is null || selectedVersion.TenantId != tenantId ||
            selectedVersion.ProgramId != programId || selectedVersion.BoundaryId != selected.RecordId ||
            selectedVersion.Revision != selected.Revision)
            return Stale();
        return selectedVersion.Content.Entries.Any(entry => entry.EntryId == selected.EntryId &&
                entry.Kind == "question")
            ? Result.Success
            : Stale();
    }

    static Result InvalidSelection() => Result.Failure(new RequestError(RequestErrorKind.Validation,
        "A handoff must select a bounded set of supported exact source versions."));

    static Result Missing() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "A selected source was not found in the requested program."));

    static Result Stale() => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        "A selected source version is no longer current."));
}

using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Services;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Boundaries.Aggregates;
using Badger.Features.Boundaries.Events;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Services;

/// <summary>Resolves the exact approved boundary effective on the Type I examination date.</summary>
public sealed class BoundaryTypeIBaselineSourceContributor(
    IBoundaryDirectoryReader boundaries, ProgramSetupWorkReadConsistency consistency)
    : ITypeIBaselineSourceContributor
{
    public string Family => "approved_boundary";

    public ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(ExaminationEngagementView engagement, CancellationToken ct) =>
        ReadAsync(engagement, new TypeIBaselineSourceReadContext(Uuid.Empty, []), ct);

    public async ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(ExaminationEngagementView engagement,
        TypeIBaselineSourceReadContext context, CancellationToken ct)
    {
        var fence = await consistency.CaptureAsync(engagement.TenantId, ct)
            .ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<TypeIBaselineSourceContribution>.Failure(fence.Error);

        var sources = new List<TypeIBaselineSourceReference>(1);
        var blockers = new List<string>();
        var scopeDifferences = new List<string>();
        var boundary = await boundaries.GetAsync(engagement.TenantId, engagement.BoundaryId, ct)
            .ConfigureAwait(false);
        if (boundary is null || boundary.TenantId != engagement.TenantId ||
            boundary.ProgramId != engagement.ProgramId ||
            boundary.BoundaryId != engagement.BoundaryId)
        {
            blockers.Add("The engagement's approved boundary is unavailable in its program.");
        }
        else
        {
            var version = await boundaries.GetEffectiveVersionAsync(engagement.TenantId,
                engagement.BoundaryId, engagement.PeriodStart, ct).ConfigureAwait(false);
            if (version is null || version.TenantId != engagement.TenantId ||
                version.BoundaryId != engagement.BoundaryId || version.ProgramId != engagement.ProgramId ||
                version.Status != "approved" || version.EffectiveFrom is not { } effectiveFrom ||
                effectiveFrom > engagement.PeriodStart || version.VersionId == Uuid.Empty ||
                version.Revision < 1)
            {
                blockers.Add("No exact approved boundary version is effective on the Type I date.");
            }
            else
            {
                if (context.RecordedThrough is not null && !(await context.RequireReceipts(engagement.TenantId)
                        .ReadAsync(new EventStreamAddress(engagement.TenantId.ToString(), SystemBoundary.Area, version.BoundaryId.ToString()), ct)
                        .ConfigureAwait(false)).Includes(fact => fact is BoundaryApproved approved && approved.ChangeCount > 0 &&
                            approved.DraftVersionId == version.VersionId && approved.Revision == version.Revision))
                    return Result<TypeIBaselineSourceContribution>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The effective boundary changed after the frozen close receipt cutoff.", true));
                try
                {
                    sources.Add(new TypeIBaselineSourceReference("approved_boundary",
                        version.BoundaryId, version.VersionId, version.Revision,
                        SnapshotContentIdentity.ApprovedBoundaryVersion(version)));
                }
                catch (SnapshotContentException)
                {
                    blockers.Add("The effective boundary version has invalid canonical content.");
                }

                var boundaryCategories = version.Content.TrustServicesCategories.ToHashSet(
                    StringComparer.Ordinal);
                var engagementCategories = engagement.TrustServicesCategories.ToHashSet(
                    StringComparer.Ordinal);
                if (!boundaryCategories.SetEquals(engagementCategories))
                {
                    const string difference =
                        "The engagement categories do not match the approved boundary categories.";
                    scopeDifferences.Add(difference);
                    blockers.Add(difference);
                }
                if (!boundaryCategories.Contains("security"))
                    blockers.Add("The approved boundary does not include the required security category.");

                foreach (var entry in version.Content.Entries.Where(static entry => entry.Unresolved))
                {
                    var difference = $"Boundary scope entry {entry.EntryId} is unresolved.";
                    scopeDifferences.Add(difference);
                    blockers.Add(difference);
                }
            }
        }

        var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(engagement.TenantId,
            fence.Value, ct).ConfigureAwait(false);
        if (!confirmed.IsSuccess)
            return Result<TypeIBaselineSourceContribution>.Failure(confirmed.Error);

        return Result<TypeIBaselineSourceContribution>.Success(
            new TypeIBaselineSourceContribution(Family, sources.AsReadOnly(),
                blockers.AsReadOnly(), scopeDifferences.AsReadOnly()));
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Events;
using Badger.Features.Examinations.Readers;
using Badger.Features.Operations.Readers;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.SystemDescription.Services;

/// <summary>Resolves one complete exact frozen snapshot population inside the accepting operation's preparation.</summary>
public sealed class SystemDescriptionSourceResolver(IAggregateReader reader, TypeIIPeriodReader periods, SystemDescriptionSnapshotSources proofs, ExaminationEngagementReader examinations)
{
    public async ValueTask<Result<SystemDescriptionResolvedSources>> ResolveAsync(Uuid tenant, Uuid program, Uuid examination,
        SystemDescriptionScope? selected, CancellationToken ct)
    {
        if (selected is null || selected.Stage == "type_i")
        {
            var engagement = await examinations.ReadAsync(tenant, program, examination, ct).ConfigureAwait(false);
            var baseline = engagement.Baseline;
            if (engagement.View is not { Status: "baseline_frozen" } || baseline is null || baseline.Status is not ("frozen" or "amended") ||
                baseline.TenantId != tenant || baseline.ProgramId != program || baseline.ExaminationEngagementId != examination ||
                selected is not null && baseline.TypeIBaselineId != selected.TypeIBaselineId)
                return Fail("The description requires the examination's current exact frozen Type I baseline.");
            var scope = selected ?? new SystemDescriptionScope("type_i", examination, baseline.TypeIBaselineId, null, null);
            var sources = baseline.Sources.Select(item => new SystemDescriptionSourceReference(item.Kind, item.RecordId, item.VersionId,
                item.Revision, item.ContentSha256, "current")).ToArray();
            var proof = await proofs.CaptureAsync(tenant, program, scope, sources, engagement.Owner.Stream, value => value switch
            {
                TypeIBaselineFrozen item => item.BaselineId == baseline.TypeIBaselineId && item.BaselineRevision == baseline.Revision && item.Change == engagement.History.BaselineContent(baseline.TypeIBaselineId),
                TypeIBaselineAmended item => item.BaselineId == baseline.TypeIBaselineId && item.BaselineRevision == baseline.Revision && item.Change == engagement.History.BaselineContent(baseline.TypeIBaselineId),
                _ => false,
            }, ct).ConfigureAwait(false);
            return Result<SystemDescriptionResolvedSources>.Success(new(scope, sources, proof));
        }
        if (selected.Stage != "type_ii" || selected.TypeIIPeriodId is not { } periodId || selected.TypeIBaselineId is not { } baselineId ||
            selected.CloseSnapshotId is not { } closeId)
            return Fail("The description requires an exact Type I baseline or Type II frozen close scope.");
        var period = await periods.ReadAsync(tenant, program, periodId, ct).ConfigureAwait(false);
        if (period.View is not { Status: "closed" } current || current.ExaminationId != examination ||
            current.CloseSnapshots.Count == 0 || current.CloseSnapshots[^1].CloseSnapshotId != closeId)
            return Fail("The description must bind the current exact frozen Type II close snapshot.");
        var plan = await reader.HydrateAsync(new TypeIIPlan(tenant, program, current.TypeIIPlanId), ct).ConfigureAwait(false);
        if (plan.Current is not { Status: "approved", Current: { } version } state || state.CurrentVersionNumber != current.TypeIIPlanVersion ||
            version.Content.ExaminationId != examination || version.Content.TypeIBaselineId != baselineId)
            return Fail("The description's Type II close is not backed by its exact approved plan and Type I baseline.");
        var selectedSources = current.CloseSnapshots[^1].SourceReferences.Select(item => new SystemDescriptionSourceReference(item.SourceType,
            item.RecordId, item.VersionId, item.Version, item.ContentSha256, "current")).ToArray();
        var reference = await proofs.CaptureAsync(tenant, program, selected, selectedSources, period.Stream, value => value is ITypeIIPeriodStateFact fact &&
            (value is ObservationPeriodCloseFrozen or TypeIIPeriodCloseAmended) && fact.Header.LatestCloseSnapshotId == closeId, ct,
            (plan.Stream, value => value is TypeIIPlanApproved approved && approved.State.CurrentVersionNumber == current.TypeIIPlanVersion &&
                approved.State.Current?.ContentSha256 == current.TypeIIPlanContentSha256)).ConfigureAwait(false);
        return Result<SystemDescriptionResolvedSources>.Success(new(selected, selectedSources, reference));
    }
    static Result<SystemDescriptionResolvedSources> Fail(string message) => Result<SystemDescriptionResolvedSources>.Failure(new RequestError(RequestErrorKind.Conflict, message));
}

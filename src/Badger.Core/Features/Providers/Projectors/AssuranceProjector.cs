using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Providers.Projectors;

/// <summary>
///     Projects every provider assurance record into the assurance directory. Each fact carries a reference to its
///     complete immutable content; the projector reads and verifies it, so the directory holds complete views and no
///     record count bounds what an owner may accept.
/// </summary>
public sealed partial class AssuranceProjector(IAssuranceProjection projection, IImmutableContentStore content)
    : IProjector,
      IProjectorHandler<AssuranceReportRecorded>, IProjectorHandler<AssuranceReportRevised>,
      IProjectorHandler<ProviderReviewRecorded>, IProjectorHandler<ProviderCoverageGapRecorded>,
      IProjectorHandler<ProviderCoverageGapClosed>,
      IProjectorHandler<ProviderCoverageGapRiskAcceptanceAdmitted>,
      IProjectorHandler<ProviderCoverageGapRiskAcceptanceLinked>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<AssuranceReportRecorded> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyReportAsync(ReportView(ev.TenantId, ev.ReportId, ev.ProviderId, 1,
            await ReadAsync<AssuranceReportContent>(ev.TenantId, ev.ContentContent, ct).ConfigureAwait(false),
            ev.ProviderRevision, ev.Actor, ev.RecordedAt), ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AssuranceReportRevised> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyReportAsync(ReportView(ev.TenantId, ev.ReportId, ev.ProviderId, ev.Revision,
            await ReadAsync<AssuranceReportContent>(ev.TenantId, ev.ContentContent, ct).ConfigureAwait(false),
            ev.ProviderRevision, ev.Actor, ev.RecordedAt), ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ProviderReviewRecorded> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        var reviewContent = await ReadAsync<ProviderReviewContent>(ev.TenantId, ev.ContentContent, ct)
            .ConfigureAwait(false);
        await projection.ApplyReviewAsync(new ProviderReviewView(ev.TenantId, ev.ReviewId, ev.ProviderId,
            AssuranceRules.Normalize(reviewContent), ev.ProviderRevision, ev.AssuranceReportRevision, ev.Actor,
            ev.RecordedAt), ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ProviderCoverageGapRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        var gapContent = await ReadAsync<ProviderCoverageGapContent>(ev.TenantId, ev.ContentContent, ct)
            .ConfigureAwait(false);
        if (ProviderCoverageGapRules.InputError(gapContent) is not null || ev.RequestId == Uuid.Empty)
            throw new InvalidOperationException("A provider coverage gap event must have valid facts and a request identity.");
        await projection.ApplyGapRecordedAsync(new ProviderCoverageGapView(ev.TenantId, ev.GapId, ev.ProviderId,
            ev.ProviderRevision, 1, ProviderCoverageGapRules.Normalize(gapContent), "open", ev.Actor, ev.RecordedAt,
            null, []), ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ProviderCoverageGapClosed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        var closure = await ReadAsync<ProviderCoverageGapClosureContent>(ev.TenantId, ev.ContentContent, ct)
            .ConfigureAwait(false);
        await projection.ApplyGapClosedAsync(ev.TenantId, ev.ProviderId, ev.GapId, ev.Revision,
            new ProviderCoverageGapClosureView(closure, ev.Actor, ev.ClosedAt) { Revision = ev.Revision }, ct)
            .ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ProviderCoverageGapRiskAcceptanceAdmitted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        var tenantId = ProviderReviewEffects.TenantOf(ev.Owner);
        var intent = await ReadAsync<ProviderRiskLinkIntent>(tenantId, ev.Intent, ct).ConfigureAwait(false);
        await projection.ApplyGapAdmissionAsync(tenantId, intent.ProviderId, intent.GapId, ev.Revision, ct)
            .ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ProviderCoverageGapRiskAcceptanceLinked> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        var link = await ReadAsync<ProviderCoverageGapRiskAcceptanceView>(ev.TenantId, ev.AcceptanceContent, ct)
            .ConfigureAwait(false);
        await projection.ApplyGapLinkAsync(ev.TenantId, ev.ProviderId, ev.GapId, link, ct).ConfigureAwait(false);
        return Result.Success;
    }

    Task<T> ReadAsync<T>(Uuid tenantId, ImmutableContentRef reference, CancellationToken ct) where T : notnull =>
        ProviderAssuranceContent.ReadAsync<T>(content, tenantId, reference, ct);

    static AssuranceReportView ReportView(Uuid tenantId, Uuid reportId, Uuid providerId, long revision,
        AssuranceReportContent reportContent, long providerRevision,
        Badger.Features.AccessControl.Models.ActorReference actor, DateTimeOffset recordedAt)
    {
        reportContent = AssuranceRules.Normalize(reportContent);
        return new AssuranceReportView(tenantId, reportId, providerId, revision, reportContent, providerRevision,
            reportContent.Exceptions!.Count, reportContent.ComplementaryControls!.Count,
            reportContent.CoverageGaps!.Count, actor, recordedAt);
    }
}

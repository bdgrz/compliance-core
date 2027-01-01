using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Queries;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Cntryl.Portia;
namespace Badger.Features.AdvisorCollaboration.Handlers;

/// <summary>Returns one source's current content only through an unexpired open handoff.</summary>
public sealed class GetAdvisorSharedSourceHandler(AdvisorHandoffReader aggregates,
    IAdvisorSharedSourceReader sources, TimeProvider clock)
    : IRequestHandler<GetAdvisorSharedSource, AdvisorSharedSourceView>
{
    static readonly HashSet<string> SourceFamilies =
    [
        with(StringComparer.Ordinal),
        "control", "policy", AdvisorRecordVersion.EvidenceArtifactKind,
        AdvisorRecordVersion.ReadinessGapKind, AdvisorRecordVersion.BoundaryQuestionKind,
    ];

    public ValueTask<Result<AdvisorSharedSourceView>> HandleAsync(
        IRequestContext<GetAdvisorSharedSource> context, CancellationToken ct) =>
        AdvisorFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<AdvisorSharedSourceView>> HandleCoreAsync(
        IRequestContext<GetAdvisorSharedSource> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.HandoffId == Uuid.Empty || request.RecordId == Uuid.Empty ||
            !SourceFamilies.Contains(request.SourceFamily) ||
            request.EntryId == Uuid.Empty)
            return Invalid();

        var handoff = await aggregates.ReadAsync(request.TenantId,
            request.ProgramId, request.HandoffId, ct).ConfigureAwait(false);
        if (!handoff.IsCreated || handoff.ProgramId != request.ProgramId ||
            handoff.Status != "ready_for_review" || handoff.ExpiresOn <
            DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime))
            return Missing();

        var selected = handoff.Selection.SingleOrDefault(source =>
            source.SourceFamily == request.SourceFamily && source.RecordId == request.RecordId &&
            source.EntryId == request.EntryId);
        if (selected is null)
            return Missing();
        var source = await sources.GetAsync(request.TenantId, request.ProgramId,
            request.HandoffId, selected, ct).ConfigureAwait(false);
        if (!source.IsSuccess)
            return source;

        handoff = await aggregates.ReadAsync(request.TenantId,
            request.ProgramId, request.HandoffId, ct).ConfigureAwait(false);
        return handoff.IsCreated && handoff.ProgramId == request.ProgramId &&
               handoff.Status == "ready_for_review" && handoff.ExpiresOn >=
               DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime) &&
               handoff.Selection.Contains(selected)
            ? source
            : Missing();
    }

    static Result<AdvisorSharedSourceView> Invalid() =>
        Result<AdvisorSharedSourceView>.Failure(new RequestError(RequestErrorKind.Validation,
            "A shared-source read requires a handoff, source family, and record identity."));

    static Result<AdvisorSharedSourceView> Missing() =>
        Result<AdvisorSharedSourceView>.Failure(new RequestError(RequestErrorKind.NotFound,
            "The selected source is not available through the requested handoff."));
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AdvisorCollaboration.Rules;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Handlers;

/// <summary>
///     Admits attributed consultant feedback on an exact selected version while the handoff is ready for review. The
///     complete contribution and the selection generation are frozen on the handoff before the 202 acknowledgment is
///     frozen on the admission, so an exact retry replays the original acknowledgment even after the handoff was
///     revised, revoked or closed; <c>IndependentChildMaterialization</c> then materializes the thread. Admission
///     shares the handoff stream with revocation and closure, so one of two racing commands is refused by the
///     stream's revision, and feedback admitted first is never discarded by a later revocation.
/// </summary>
public sealed class RecordAdvisorFeedbackHandler(NativeOperationExecutor operations, AdvisorHandoffReader handoffs, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<RecordAdvisorFeedback, OperationAcceptedResponse>
{
    const string CommandKind = "RecordAdvisorFeedback";

    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<RecordAdvisorFeedback> context, CancellationToken ct) =>
        AdvisorFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<OperationAcceptedResponse>> HandleCoreAsync(
        IRequestContext<RecordAdvisorFeedback> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!AdvisorHandoffCommandActor.TryGet(context, request.TenantId, out var actor))
            return Failure(RequestErrorKind.Forbidden, "Recording advisor feedback requires a personal HTTP actor.");
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.HandoffId == Uuid.Empty || request.FeedbackId == Uuid.Empty ||
            request.RecordId == Uuid.Empty || request.ExpectedHandoffRevision < 0 ||
            request.SelectedSource is null && request.RecordVersionId == Uuid.Empty ||
            request.SelectedSource is { } selected && (!selected.IsSupported ||
                selected.RecordId != request.RecordId || selected.VersionId != request.RecordVersionId) ||
            string.IsNullOrWhiteSpace(request.Kind) || string.IsNullOrWhiteSpace(request.Body))
            return Failure(RequestErrorKind.Validation,
                "Advisor feedback requires tenant, program, handoff, feedback, record, version, kind, body and a non-negative expected handoff revision.");

        var sourceVersion = request.SelectedSource ?? new AdvisorRecordVersion(request.RecordId, request.RecordVersionId);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var canonical = request with { Body = request.Body.Trim() };
        var owner = new AdvisorHandoff(request.TenantId, request.ProgramId, request.HandoffId).Stream;
        var provenance = AdvisorContent.Provenance(request.FeedbackId, CommandKind, owner, actor,
            (ulong)request.ExpectedHandoffRevision, AuthoredIntentDigest.Compute(canonical), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        ImmutableContentRef? intent = null;
        AdvisorPreparedCut? preparedCut = null;
        var outcome = await operations.ExecuteAsync(new NativeOperation<AdvisorHandoff>(binding,
            () => new AdvisorHandoff(request.TenantId, request.ProgramId, request.HandoffId, request.FeedbackId),
            handoff => handoff.Acceptance,
            async (handoff, token) =>
            {
                preparedCut = AdvisorPreparedCut.Capture(handoff);
                if (!AdvisorHandoffRules.InProgram(handoff, request.ProgramId))
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound,
                        "The advisor handoff was not found in the requested program."));
                var prepared = handoff.PrepareAdmit(request.ExpectedHandoffRevision, today);
                if (!prepared.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                if (!AdvisorHandoffRules.FeedbackKinds.Contains(request.Kind) || !sourceVersion.HasValidIdentity)
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation,
                        "Feedback must target a selected exact version and include a supported kind, body, and author."));
                var current = await handoffs.ReadAsync(handoff, request.TenantId, token).ConfigureAwait(false);
                if (!current.Selection.Contains(sourceVersion))
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation,
                        "Feedback must target a selected exact version and include a supported kind, body, and author."));
                var authored = await AdvisorContent.WriteAsync(content, request.TenantId,
                    AdvisorContent.FeedbackAuthoredSchema, canonical, token).ConfigureAwait(false);
                intent = await AdvisorContent.WriteAsync(content, request.TenantId,
                    ChildAdmissionIntent.Schema, new ChildAdmissionIntent(AdvisorContent.Header(provenance, now),
                        request.HandoffId, (ulong)handoff.Generation, AdmittedChildKind.AdvisorFeedback,
                        request.FeedbackId, authored,
                        await AdvisorContent.EmptyProofsAsync(content, request.TenantId, request.FeedbackId, token)
                            .ConfigureAwait(false), (ulong)request.ExpectedHandoffRevision + 1), token).ConfigureAwait(false);
                return Result<FirstResponseDescriptor>.Success(await AdvisorContent.AcceptedResponseAsync(content,
                    request.TenantId, request.FeedbackId, RegisterFirmStaffHandler.StatusUrlTemplate, now, token)
                    .ConfigureAwait(false));
            },
            (AdvisorHandoff handoff, ImmutableContentRef acknowledgment) =>
            {
                var guarded = handoff.PrepareAdmit(request.ExpectedHandoffRevision, today);
                if (!guarded.IsSuccess)
                    return guarded;
                return preparedCut is null || !preparedCut.Matches(handoff)
                    ? AdvisorPreparedCut.Changed()
                    : handoff.AdmitFeedback(provenance, intent!, today, acknowledgment);
            }), context, ct).ConfigureAwait(false);
        return await AdvisorContent.AcknowledgmentAsync(content, request.TenantId, outcome, ct).ConfigureAwait(false);
    }

    static Result<OperationAcceptedResponse> Failure(RequestErrorKind kind, string message) =>
        Result<OperationAcceptedResponse>.Failure(new RequestError(kind, message));
}

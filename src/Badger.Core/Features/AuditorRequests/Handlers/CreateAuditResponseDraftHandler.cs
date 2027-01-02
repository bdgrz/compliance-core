using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.History;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditorRequests.Projections;
using Badger.Features.AuditorRequests.Rules;
using Badger.Features.AuditorRequests.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Handlers;

/// <summary>
///     Admits one response draft on the open request. The complete normalized draft, the request's review policy and
///     the request generation are frozen on the request before the 202 acknowledgment is frozen on the admission, so an
///     exact retry replays the original acknowledgment even after the request changed; the response owner is then
///     materialized by <c>IndependentChildMaterialization</c>. A request that is resolving or resolved admits nothing.
/// </summary>
sealed class CreateAuditResponseDraftHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IDomainEventReader events,
    AuditorResponseEvidence evidence, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<CreateAuditResponseDraft, OperationAcceptedResponse>
{
    const string CommandKind = "CreateAuditResponseDraft";

    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<CreateAuditResponseDraft> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!AuditorRequestCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return AuditorCommands.Forbidden<OperationAcceptedResponse>(
                "Creating an audit response requires a personal HTTP actor.");
        if (request.ResponseId == Uuid.Empty || request.RequestId == Uuid.Empty || request.ExpectedRequestRevision < 0)
            return AuditorCommands.Validation<OperationAcceptedResponse>(
                "A response requires its own identity and a non-negative expected request revision.");
        var now = clock.GetUtcNow();
        var address = new AuditorRequest(request.TenantId, request.ProgramId, request.RequestId, request.ResponseId);
        var provenance = AuditorContent.Provenance(request.ResponseId, CommandKind, address.Stream,
            AuditorCommands.Actor(actorMemberId, actorDisplay), (ulong)request.ExpectedRequestRevision,
            AuditorCommands.Digest(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        ImmutableContentRef? intent = null;
        FirstResponseDescriptor? response = null;
        AuditorRequestPreparedCut? preparedCut = null;
        AuditorRequestHistorySnapshot? history = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<AuditorRequest>(binding,
            () => new AuditorRequest(request.TenantId, request.ProgramId, request.RequestId, request.ResponseId),
            auditorRequest => auditorRequest.Acceptance,
            async (snapshot, prepareCt) =>
            {
                history = await AuditorRequestHistory.ReadAsync(events, snapshot, prepareCt).ConfigureAwait(false);
                var terms = await AuditorCommands.TermsAsync(content, request.TenantId, snapshot, prepareCt).ConfigureAwait(false);
                if (!terms.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(terms.Error!);
                var prepared = snapshot.PrepareResponse(request.ExpectedRequestRevision, request.SupersedesResponseId,
                    history);
                if (!prepared.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                var superseded = await RequireSupersedableAsync(request, prepareCt).ConfigureAwait(false);
                if (!superseded.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(superseded.Error!);
                var normalized = AuditorRequestRules.Response(request.Summary, request.EvidenceArtifactIds);
                if (normalized is not { } draft)
                    return AuditorCommands.Validation<FirstResponseDescriptor>(
                        "A response draft requires a stable identity and bounded content.");
                var available = await evidence.RequireAvailableAsync(context, request.TenantId, draft.EvidenceArtifactIds, prepareCt)
                .ConfigureAwait(false);
                if (!available.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(available.Error!);
                var authored = await AuditorContent.WriteAsync(content, request.TenantId, AuditorContent.ResponseDraftSchema,
                new AuditorResponseDraftContent(request.ProgramId, request.RequestId, request.ResponseId, draft.Summary,
                    draft.EvidenceArtifactIds, terms.Value!.RequiresInternalReview, actorMemberId, actorDisplay, now), prepareCt)
                .ConfigureAwait(false);
                intent = await AuditorContent.WriteAsync(content, request.TenantId, ChildAdmissionIntent.Schema,
                new ChildAdmissionIntent(AuditorContent.Header(provenance, now), request.RequestId,
                    (ulong)snapshot.Generation, AdmittedChildKind.AuditorResponse, request.ResponseId, authored,
                    await AuditorContent.EmptyProofsAsync(content, request.TenantId, request.ResponseId, prepareCt)
                        .ConfigureAwait(false), (ulong)request.ExpectedRequestRevision + 1), prepareCt).ConfigureAwait(false);
                response = await AuditorContent.AcceptedResponseAsync(content, request.TenantId, request.ResponseId, now, prepareCt)
                .ConfigureAwait(false);
                preparedCut = AuditorRequestPreparedCut.Capture(snapshot);
                return Result<FirstResponseDescriptor>.Success(response!);
            },
            (AuditorRequest auditorRequest, ImmutableContentRef acknowledgment) =>
            {
                if (preparedCut?.Matches(auditorRequest) != true)
                    return AuditorRequestPreparedCut.Changed();
                return auditorRequest.AdmitResponse(provenance, intent!, request.SupersedesResponseId, acknowledgment,
                    history!);
            }), context, ct).ConfigureAwait(false);
        return await AuditorContent.ResponseAsync<OperationAcceptedResponse>(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }

    /// <summary>
    ///     A response is superseded only after the auditor declined it. Its disposition is final on its own stream, so
    ///     this answer cannot change before the admission commits.
    /// </summary>
    async ValueTask<Result> RequireSupersedableAsync(CreateAuditResponseDraft request, CancellationToken ct)
    {
        if (request.SupersedesResponseId is not { } supersededId)
            return Result.Success;
        var superseded = await reader.HydrateAsync(new AuditorResponse(request.TenantId, request.ProgramId,
            request.RequestId, supersededId), ct).ConfigureAwait(false);
        return superseded.Disposition is { } disposition && disposition.Outcome != "accepted"
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only a delivered response with a disposition other than accepted can be superseded."));
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.History;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditorRequests.Projections;
using Badger.Features.AuditorRequests.Rules;
using Badger.Features.AuditorRequests.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditorRequests.Handlers;

/// <summary>
///     Accepts the resolution of a request at its owner revision. Admission seals response, comment and sample admission
///     for the request generation, requires the response selection to equal every current response (neither discarded
///     nor superseded), and freezes the child manifest of those responses and every admitted comment and selection, the authored decision and the exact source uses before the 202 acknowledgment.
///     A response that is already materialized without an accepted external disposition is refused here; everything else
///     is proven by <c>AuditorRequestResolutionProcess</c>, which appends the resolution once every response is held.
/// </summary>
public sealed class ResolveAuditorRequestHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IDomainEventReader events,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<ResolveAuditorRequest, OperationAcceptedResponse>
{
    const string CommandKind = "ResolveAuditorRequest";

    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<ResolveAuditorRequest> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!AuditorRequestCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return AuditorCommands.Forbidden<OperationAcceptedResponse>(
                "Resolving an auditor request requires a personal HTTP actor.");
        if (request.CommandId == Uuid.Empty || request.RequestId == Uuid.Empty || request.ExpectedRevision < 0)
            return AuditorCommands.Validation<OperationAcceptedResponse>(
                "A resolution requires a command id and a non-negative expected revision.");
        var now = clock.GetUtcNow();
        var actor = AuditorCommands.Actor(actorMemberId, actorDisplay);
        var address = new AuditorRequest(request.TenantId, request.ProgramId, request.RequestId, request.CommandId);
        var provenance = AuditorContent.Provenance(request.CommandId, CommandKind, address.Stream, actor,
            (ulong)request.ExpectedRevision, AuditorCommands.Digest(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        ImmutableContentRef? intent = null;
        FirstResponseDescriptor? response = null;
        AuditorRequestPreparedCut? preparedCut = null;
        AuditorRequestHistorySnapshot? history = null;
        IReadOnlySet<Uuid>? discarded = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<AuditorRequest>(binding,
            () => new AuditorRequest(request.TenantId, request.ProgramId, request.RequestId, request.CommandId),
            auditorRequest => auditorRequest.Acceptance,
            async (snapshot, prepareCt) =>
            {
                history = await AuditorRequestHistory.ReadAsync(events, snapshot, prepareCt).ConfigureAwait(false);
                var frozen = await FreezeAsync(request, snapshot, history, provenance, actorMemberId, actor, now, prepareCt)
                    .ConfigureAwait(false);
                if (!frozen.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(frozen.Error!);
                (intent, response, discarded) = frozen.Value;
                preparedCut = AuditorRequestPreparedCut.Capture(snapshot);
                return Result<FirstResponseDescriptor>.Success(response!);
            },
            (AuditorRequest auditorRequest, ImmutableContentRef acknowledgment) =>
            {
                if (preparedCut?.Matches(auditorRequest) != true)
                    return AuditorRequestPreparedCut.Changed();
                return auditorRequest.AcceptResolution(provenance, intent!, request.ResponseIds, discarded!,
                    acknowledgment, history!);
            }), context, ct)
            .ConfigureAwait(false);
        return await AuditorContent.ResponseAsync<OperationAcceptedResponse>(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }

    async ValueTask<Result<(ImmutableContentRef Intent, FirstResponseDescriptor Response, IReadOnlySet<Uuid> Discarded)>> FreezeAsync(
        ResolveAuditorRequest request, AuditorRequest snapshot, AuditorRequestHistorySnapshot history, OperationProvenance provenance, Uuid actorMemberId,
        ActorReference actor, DateTimeOffset now, CancellationToken ct)
    {
        var scoped = await AuditorCommands.TermsAsync(content, request.TenantId, snapshot, ct).ConfigureAwait(false);
        if (!scoped.IsSuccess)
            return Result<(ImmutableContentRef, FirstResponseDescriptor, IReadOnlySet<Uuid>)>.Failure(scoped.Error!);
        if (request.ResponseIds is null || request.ResponseIds.Count == 0 ||
            request.ResponseIds.Any(static id => id == Uuid.Empty) ||
            request.ResponseIds.Distinct().Count() != request.ResponseIds.Count)
            return Fail(RequestErrorKind.Validation,
                "A resolution names a nonempty, duplicate-free selection of admitted responses.");
        var resolution = AuditorRequestRules.CleanText(request.Resolution);
        if (!AuditorRequestRules.Bounded(resolution, 1, AuditorRequestRules.MaximumRationaleLength))
            return Fail(RequestErrorKind.Validation, "Request resolution needs a bounded explanation.");
        var tenant = request.TenantId;
        var owners = new Dictionary<Uuid, AuditorResponse>();
        foreach (var admitted in history.Responses)
            owners.Add(admitted.Operation.LogicalId, await reader.HydrateAsync(new AuditorResponse(tenant,
                request.ProgramId, request.RequestId, admitted.Operation.LogicalId), ct).ConfigureAwait(false));
        var discarded = owners.Where(static owner => owner.Value.IsDiscarded).Select(static owner => owner.Key).ToHashSet();
        var prepared = snapshot.PrepareResolution(request.ExpectedRevision, request.ResponseIds, discarded, history);
        if (!prepared.IsSuccess)
            return Result<(ImmutableContentRef, FirstResponseDescriptor, IReadOnlySet<Uuid>)>.Failure(prepared.Error!);

        // A response that is already materialized without an accepted external disposition can never be held, so the
        // resolution is refused instead of accepted and canceled. Unmaterialized responses are proven by the process.
        var current = history.CurrentResponses(discarded);
        if (current.Select(fact => owners[fact.Operation.LogicalId]).Any(static owner =>
                owner.IsMaterialized && owner.Disposition?.Outcome != "accepted"))
            return Fail(RequestErrorKind.Conflict,
                "A request can be resolved only after every current response has an accepted external disposition.");

        var tenantRealm = tenant.ToString();
        var children = current.Select(fact => new AdmittedRequestChild(fact.Operation.LogicalId,
                AdmittedRequestChildKind.Response, NativeFactReference.Of(snapshot.Stream, fact)))
            .Concat(history.Comments.Select(fact => new AdmittedRequestChild(fact.Operation.LogicalId,
                AdmittedRequestChildKind.Comment, NativeFactReference.Of(snapshot.Stream, fact))))
            .Concat(history.Selections.Select(fact => new AdmittedRequestChild(fact.Operation.LogicalId,
                AdmittedRequestChildKind.SampleSelection, NativeFactReference.Of(snapshot.Stream, fact))))
            .OrderBy(child => (int)child.Kind).ThenBy(child => child.ChildId.ToString(), StringComparer.Ordinal)
            .ToArray();
        var uses = current
            .Select(fact => new SourceUseRequirement(new AuditorResponse(tenant, request.ProgramId, request.RequestId,
                    fact.Operation.LogicalId).Stream, NativeFactReference.Of(snapshot.Stream, fact), 0,
                SourceUsePurpose.RequestResolution, fact.Intent))
            .OrderBy(use => use.SourceOwner.Resource, Badger.Features.Kernel.Services.StreamKeyOrder.Instance).ToArray();
        var decision = new AuditorResolutionDecision(request.CommandId, request.ProgramId, resolution,
            AuditorRequestRules.Frozen(request.ResponseIds), actorMemberId, actor, now);
        var decisionReference = await AuditorContent.WriteAsync(content, tenant, AuditorContent.DecisionSchema, decision,
            ct).ConfigureAwait(false);
        var childManifest = await ImmutableSelectionManifests.WriteAsync<AdmittedRequestChild>(content, tenantRealm,
            Uuid.CreateVersion4(), AuditorContent.AdmittedChildSchema, children, SelectionOrder.CanonicalKey, ct)
            .ConfigureAwait(false);
        var useManifest = await ImmutableSelectionManifests.WriteAsync<SourceUseRequirement>(content, tenantRealm,
            Uuid.CreateVersion4(), SourceUseRequirement.Schema, uses, SelectionOrder.CanonicalKey, ct)
            .ConfigureAwait(false);
        var intent = await AuditorContent.WriteAsync(content, tenant, ClosureIntent.Schema, new ClosureIntent(
            AuditorContent.Header(provenance, now), ClosureParentKind.AuditorRequest, request.RequestId,
            (ulong)snapshot.Generation, childManifest, decisionReference, useManifest, null), ct).ConfigureAwait(false);
        var acknowledgment = await AuditorContent.AcceptedResponseAsync(content, tenant, request.CommandId, now, ct)
            .ConfigureAwait(false);
        return Result<(ImmutableContentRef, FirstResponseDescriptor, IReadOnlySet<Uuid>)>.Success((intent, acknowledgment, discarded));
    }

    static Result<(ImmutableContentRef, FirstResponseDescriptor, IReadOnlySet<Uuid>)> Fail(RequestErrorKind kind, string message) =>
        Result<(ImmutableContentRef, FirstResponseDescriptor, IReadOnlySet<Uuid>)>.Failure(new RequestError(kind, message));
}

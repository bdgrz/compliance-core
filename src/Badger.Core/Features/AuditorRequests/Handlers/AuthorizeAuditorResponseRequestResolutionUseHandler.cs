using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.AuditorRequests.Handlers;

/// <summary>
///     The auditor response pair of the generic acquire receiver: it holds the exact response a resolution pinned. A
///     response that is not materialized yet is a transient wait, so an accepted but unmaterialized response blocks the
///     resolution without ever failing it. A response without an accepted external disposition for its delivered version,
///     or a resolution that ended, aborts the resolution and fences every use.
/// </summary>
sealed class AuthorizeAuditorResponseRequestResolutionUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, AuditorRequestResolutionVerifier verifier,
    AuditorRequestResolutionFences fences)
    : AuthorizeSourceUseHandler<AuditorResponse, AuthorizeAuditorResponseRequestResolutionUse>(reader, executor, content,
        clock)
{
    protected override AuditorResponse Open(AuthorizeAuditorResponseRequestResolutionUse request, Uuid selectedCommandId) =>
        new(Tenant(request.Target), request.ProgramId, request.ReceivingOwnerId, request.SourceOwnerId, selectedCommandId);

    protected override async ValueTask<Result<SourceUseSource>> VerifyAsync(
        AuthorizeAuditorResponseRequestResolutionUse request, CancellationToken ct)
    {
        var resolution = await verifier.VerifyAcceptedAsync(request.Source, request.Intent, request.OperationId,
            request.CommandId, ct).ConfigureAwait(false);
        if (resolution.Error is not null)
            return Result<SourceUseSource>.Failure(resolution.Error);
        var (auditorRequest, intent, decision, tenant) = (resolution.Request!, resolution.Intent!, resolution.Decision!,
            resolution.TenantId);
        IReadOnlyList<AdmittedRequestChild> children;
        try
        {
            children = await AuditorRequestResolutionProofs.ChildrenAsync(Content, tenant, intent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return Fail($"The admitted child manifest cannot be verified: {exception.Message}", true);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Fail($"The admitted child manifest cannot be verified: {exception.Message}", false);
        }

        if (request.ReceivingOwnerId != intent.ParentId || request.ProgramId != decision.ProgramId ||
            request.Generation != (long)intent.ParentGeneration || children.All(child =>
                child.Kind != AdmittedRequestChildKind.Response || child.ChildId != request.SourceOwnerId))
            return Fail("The authorization differs from the frozen resolution response set.", false);

        var terminal = auditorRequest.TerminalResolution(request.OperationId);
        var superseded = terminal is AuditorRequestResolved ? "The resolution already resolved the request." : null;
        var response = await verifier.HydrateAsync(Open(request, request.CommandId), ct).ConfigureAwait(false);
        var key = AuditorRequestResolutionEffects.UseKey(intent, response.Stream);
        if (superseded is not null)
            return Result<SourceUseSource>.Success(new SourceUseSource(intent.Header, request.Intent, key,
                Placeholder(response, intent), nameof(AuthorizeAuditorResponseRequestResolutionUse), null, superseded));
        if (!response.IsMaterialized)
            return Fail("The auditor response is not materialized yet.", true);
        if (response.CurrentContentFactById(request.SourceContentEventId) is not { } pinned)
            return Fail("The pinned auditor response fact does not exist.", false);
        if (resolution.History!.Responses.All(fact => fact.Operation.LogicalId != request.SourceOwnerId))
            return Fail("The response was not admitted by this request.", false);

        var disposition = response.Disposition;
        var refusal = terminal is AuditorRequestResolutionCanceled ? "The resolution was canceled."
            : response.Delivery is null || disposition is not { Outcome: "accepted" }
                ? "The response has no accepted external disposition for its delivered version."
                : null;
        var facts = new ResponseResolutionFacts(request.SourceOwnerId, (int)(response.Delivery?.Version ?? 0),
            disposition?.Outcome ?? string.Empty,
            disposition is null ? null : NativeFactReference.Of(response.Stream, disposition), refusal);
        var factsReference = await AuditorContent.WriteDeterministicAsync(Content, tenant, request.CommandId,
            AuditorContent.ResponseFactsSchema, facts, ct).ConfigureAwait(false);
        var requirement = new SourceUseRequirement(response.Stream, NativeFactReference.Of(response.Stream, pinned),
            request.ExpectedContentRevision, SourceUsePurpose.RequestResolution, factsReference);
        return Result<SourceUseSource>.Success(new SourceUseSource(intent.Header, request.Intent, key, requirement,
            nameof(AuthorizeAuditorResponseRequestResolutionUse), null, null));
    }

    protected override async ValueTask<Result> VerifyPinnedAsync(AuditorResponse owner, SourceUseRequirement requirement,
        CancellationToken ct)
    {
        if (!owner.IsMaterialized)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The auditor response is not materialized yet.", true));
        if (!IsPinned(owner, requirement))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The auditor response changed after the resolution pinned it.", false));
        ResponseResolutionFacts facts;
        try
        {
            facts = await AuditorContent.ReadAsync<ResponseResolutionFacts>(Content,
                Uuid.Parse(owner.Stream.Realm, CultureInfo.InvariantCulture), requirement.RequiredFacts, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The pinned response facts cannot be verified: {exception.Message}", true));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The pinned response facts cannot be verified: {exception.Message}", false));
        }

        return facts.Refusal is null
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict, facts.Refusal, false));
    }

    protected override bool IsPinned(AuditorResponse owner, SourceUseRequirement requirement) =>
        owner.Latest is { } latest && latest.Metadata.EventId == requirement.ContentEvent.EventId &&
        (ulong)owner.Revision == requirement.ResourceRevision;

    protected override Func<AuditorResponse, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (AuditorResponse response, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            response.AuthorizeResolutionUse(provenance, intent, generation);

    protected override async ValueTask<Result<ReceiverOutcome>> RefuseAsync(
        AuthorizeAuditorResponseRequestResolutionUse request, SourceUseSource source, string reason,
        IExecutionContext context, CancellationToken ct)
    {
        var resolution = await verifier.VerifyAcceptedAsync(request.Source, request.Intent, request.OperationId,
            request.CommandId, ct).ConfigureAwait(false);
        return resolution.Error is not null
            ? Result<ReceiverOutcome>.Failure(resolution.Error)
            : await fences.AbortAsync(resolution, request.Source, request.Intent, reason, request.SourceOwnerId, context,
                ct).ConfigureAwait(false);
    }

    /// <summary>A superseded acquisition is a no-op, so its requirement is never pinned or granted.</summary>
    static SourceUseRequirement Placeholder(AuditorResponse response, ClosureIntent intent) =>
        new(response.Stream, new NativeFactReference(response.Stream, Uuid.Empty, 0), 0,
            SourceUsePurpose.RequestResolution, intent.AuthoredDecision);

    static Uuid Tenant(EventStreamAddress stream) => Uuid.Parse(stream.Realm, CultureInfo.InvariantCulture);

    static Result<SourceUseSource> Fail(string message, bool transient) =>
        Result<SourceUseSource>.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
}

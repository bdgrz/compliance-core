using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Reactors;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.Tenants.Handlers;

/// <summary>
///     Accepts an invitation on the invitation owner the route's invitation id selects. An exact retry of an
///     accepted operation replays the original acceptance even after the offer's expiry; a changed actor or recipient
///     conflicts. The token is verified inside the owner and never enters the authored intent. After the acceptance
///     commits or replays, the mailbox claim of exactly this invitation and generation is released; a failed
///     release is returned so that the same retry completes it.
/// </summary>
public sealed class AcceptTenantInvitationHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IAggregateExecutor executor, IRequestBus bus, TenantInvitationMailboxes mailboxes,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<AcceptTenantInvitation>
{
    /// <summary>Schema of the complete guest program scope an acceptance freezes.</summary>
    public const string GuestScopeSchema = "TenantInvitationAccepted.GuestProgramIdsManifest.v1";

    public async ValueTask<Result> HandleAsync(IRequestContext<AcceptTenantInvitation> context, CancellationToken ct)
    {
        var request = context.Request;
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("AcceptTenantInvitationAuthorizer must reject this actor.");
        if (request.InvitationId == Uuid.Empty || request.TenantId == Uuid.Empty)
            return Failure(RequestErrorKind.Validation, "An invitation id and tenant are required.");
        if (!EmailAddresses.TryNormalize(request.EmailAddress, out var normalized))
            return Failure(RequestErrorKind.Validation, "Enter a valid email address.");

        var logicalId = TenantInvitationIds.AcceptanceOf(request.InvitationId);
        var now = clock.GetUtcNow();
        var current = await reader.HydrateAsync(Hydrate(request, logicalId), ct).ConfigureAwait(false);
        var acceptedAt = current.AcceptanceStarted?.StartedAt ?? now;
        var provenance = Provenance(request, context.Actor, normalized, acceptedAt, logicalId);
        var binding = AcceptedOperationBinding.Of(provenance);
        var realm = request.TenantId.ToString();
        var decision = current.Acceptance.Decide(binding);
        if (decision == NativeAcceptanceDecision.Conflict)
            return Failure(RequestErrorKind.Conflict, "The invitation acceptance conflicts with its recorded outcome.");

        if (decision != NativeAcceptanceDecision.Replayed)
        {
            if (current.IsAcceptanceRefused)
            {
                var released = await ReleaseRefusedAsync(context, request.TenantId, current, ct).ConfigureAwait(false);
                return released.IsSuccess
                    ? Failure(RequestErrorKind.Conflict, "The invitation acceptance was refused.")
                    : released;
            }

            var prepared = current.PrepareAccept(userId, normalized, request.Token, now);
            if (!prepared.IsSuccess)
                return prepared;

            if (current.AcceptanceStarted is null)
            {
                var member = await reader.HydrateAsync(new Member(request.TenantId, userId), ct)
                    .ConfigureAwait(false);
                if (member.HasLiveEpisode)
                    return Failure(RequestErrorKind.Conflict, "This user already has a live membership episode.");
                var scope = await FreezeGuestScopeAsync(current, request.TenantId, ct).ConfigureAwait(false);
                var reserved = await EnsureAcceptanceStartedAsync(context, request, userId, normalized, now, scope, ct)
                    .ConfigureAwait(false);
                if (!reserved.IsSuccess)
                {
                    // A competing acceptance may have completed since the first read. An accepted invitation always
                    // decides this logical operation, so handling it again replays it or conflicts.
                    var latest = await reader.HydrateAsync(Hydrate(request, logicalId), ct).ConfigureAwait(false);
                    return latest.IsAccepted
                        ? await HandleAsync(context, ct).ConfigureAwait(false)
                        : Result.Failure(reserved.Error!);
                }
                current = reserved.Value!;
                acceptedAt = current.AcceptanceStarted!.StartedAt;
                provenance = Provenance(request, context.Actor, normalized, acceptedAt, logicalId);
                binding = AcceptedOperationBinding.Of(provenance);
            }

            var acceptanceStarted = current.AcceptanceStarted ??
                throw new InvalidOperationException("An invitation acceptance must be durably reserved before Member admission.");
            if (acceptanceStarted.UserId != userId)
                return Failure(RequestErrorKind.Conflict, "The invitation acceptance is reserved for another user.");
            var guestPrograms = acceptanceStarted.AcceptedGuestProgramIdsManifest is { } manifest
                ? await content.ReadJsonAsync<IReadOnlyList<Uuid>>(realm, manifest, ct).ConfigureAwait(false)
                : null;
            var registration = new RegisterMember(TenantInvitationIds.MemberRegistrationOf(request.InvitationId,
                request.TenantId, userId), request.TenantId, userId, current.Affiliation!, current.GuestExpiresOn,
                guestPrograms);
            var registrationActor = RequestActor.CreateSystem($"reactor:{TenantInvitationReactor.WorkloadName}",
                "bdgrz.system");
            var registered = await bus.SendAsync(registration, registrationActor, ct).ConfigureAwait(false);
            if (!registered.IsSuccess && registered.Error == Member.LiveEpisodeConflict)
            {
                var refused = await RecordMemberRefusalAsync(context, request, userId, ct).ConfigureAwait(false);
                if (!refused.IsSuccess)
                    return refused;
                var released = await ReleaseRefusedAsync(context, request.TenantId, current, ct).ConfigureAwait(false);
                return released.IsSuccess ? registered : released;
            }
            if (!registered.IsSuccess)
                return registered;
        }

        var scopeManifest = current.AcceptanceStarted?.AcceptedGuestProgramIdsManifest;
        var response = await TenantInvitationResponses.FreezeUnitAsync(content, realm, logicalId, ct)
            .ConfigureAwait(false);
        var accepted = await operations.ExecuteAsync(new NativeOperation<TenantInvitation>(binding,
            () => Hydrate(request, logicalId), invitation => invitation.Acceptance,
            invitation =>
            {
                var prepared = invitation.PrepareAccept(userId, normalized, request.Token, now);
                return prepared.IsSuccess
                    ? Result<FirstResponseDescriptor>.Success(response)
                    : Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            },
            (TenantInvitation invitation, ImmutableContentRef frozen) => invitation.Accept(provenance, frozen, userId,
                normalized, request.Token, acceptedAt, scopeManifest)), context, ct).ConfigureAwait(false);
        var result = TenantInvitationResponses.Of(accepted);
        if (!result.IsSuccess)
            return result;

        return await mailboxes.ReleaseAsync(context, request.TenantId, current.EmailAddress!, request.InvitationId,
            current.MailboxGeneration, TenantInvitationMailboxClaim.AcceptedReason, ct).ConfigureAwait(false);
    }

    async ValueTask<Result<TenantInvitation>> EnsureAcceptanceStartedAsync(IExecutionContext context,
        AcceptTenantInvitation request, Uuid userId, string emailAddress, DateTimeOffset now,
        ImmutableContentRef? acceptedGuestProgramIdsManifest, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var result = await executor.ExecuteAsync(new TenantInvitation(request.TenantId, request.InvitationId),
                    invitation => AggregateOutcome.CommitOnSuccess(invitation.StartAcceptance(userId, emailAddress,
                        request.Token, now, acceptedGuestProgramIdsManifest)), context, ct).ConfigureAwait(false);
                if (!result.IsSuccess)
                    return Result<TenantInvitation>.Failure(result.Error!);
                var current = await reader.HydrateAsync(new TenantInvitation(request.TenantId, request.InvitationId), ct)
                    .ConfigureAwait(false);
                return current.AcceptanceStarted is { } started && started.UserId == userId
                    ? Result<TenantInvitation>.Success(current)
                    : Result<TenantInvitation>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The invitation acceptance is reserved for another user."));
            }
            catch (EventStreamConcurrencyException) when (attempt < 4)
            {
                // A competing acceptance reserved first; reload and decide against its committed owner.
            }
        }
    }

    async ValueTask<Result> RecordMemberRefusalAsync(IExecutionContext context,
        AcceptTenantInvitation request, Uuid userId, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await executor.ExecuteAsync(new TenantInvitation(request.TenantId, request.InvitationId),
                    invitation => AggregateOutcome.CommitOnSuccess(invitation.RefuseAcceptance(userId,
                        TenantInvitation.MemberLiveEpisodeReason, clock.GetUtcNow())), context, ct)
                    .ConfigureAwait(false);
            }
            catch (EventStreamConcurrencyException) when (attempt < 4)
            {
                // A duplicate completion or acceptance append won; reload and resolve the committed outcome.
            }
        }
    }

    ValueTask<Result> ReleaseRefusedAsync(IExecutionContext context, Uuid tenantId, TenantInvitation invitation,
        CancellationToken ct) =>
        mailboxes.ReleaseAsync(context, tenantId, invitation.EmailAddress!, invitation.Id,
            invitation.MailboxGeneration, TenantInvitationMailboxClaim.RefusedReason, ct);

    async ValueTask<ImmutableContentRef?> FreezeGuestScopeAsync(TenantInvitation invitation, Uuid tenantId,
        CancellationToken ct)
    {
        if (invitation.GuestProgramIdsManifest is not { } offered)
            return null;
        var realm = tenantId.ToString();
        var programIds = await content.ReadJsonAsync<IReadOnlyList<Uuid>>(realm, offered, ct).ConfigureAwait(false);
        return await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), GuestScopeSchema, programIds, ct)
            .ConfigureAwait(false);
    }

    static OperationProvenance Provenance(AcceptTenantInvitation request, System.Security.Claims.ClaimsPrincipal actor,
        string normalizedEmailAddress, DateTimeOffset acceptedAt, Uuid logicalId)
    {
        var actorReference = RegisterMemberHandler.ActorOf(actor)!;
        var owner = new TenantInvitation(request.TenantId, request.InvitationId).Stream;
        return new OperationProvenance(logicalId, logicalId, null, nameof(AcceptTenantInvitation), actorReference,
            owner, "initial", null, AuthoredIntentDigest.Compute(new TenantInvitationAcceptanceIntent(
                request.InvitationId, request.TenantId, normalizedEmailAddress)), acceptedAt, owner, owner);
    }

    static TenantInvitation Hydrate(AcceptTenantInvitation request, Uuid logicalId) =>
        new(request.TenantId, request.InvitationId, logicalId);

    static Result Failure(RequestErrorKind kind, string message) => Result.Failure(new RequestError(kind, message));
}

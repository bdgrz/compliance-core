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
    TenantInvitationMailboxes mailboxes, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<AcceptTenantInvitation>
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
        var actor = RegisterMemberHandler.ActorOf(context.Actor)!;
        var owner = new TenantInvitation(request.TenantId, request.InvitationId).Stream;
        var now = clock.GetUtcNow();
        var provenance = new OperationProvenance(logicalId, logicalId, null, nameof(AcceptTenantInvitation), actor,
            owner, "initial", null, AuthoredIntentDigest.Compute(new TenantInvitationAcceptanceIntent(
                request.InvitationId, request.TenantId, normalized)), now, owner, owner);
        var binding = AcceptedOperationBinding.Of(provenance);
        var realm = request.TenantId.ToString();

        var current = await reader.HydrateAsync(Hydrate(request, logicalId), ct).ConfigureAwait(false);
        var isNewAcceptance = current.Acceptance.Decide(binding) == NativeAcceptanceDecision.None;
        if (isNewAcceptance)
        {
            var prepared = current.PrepareAccept(userId, normalized, request.Token, now);
            if (!prepared.IsSuccess)
                return prepared;
            var member = await reader.HydrateAsync(new Member(request.TenantId, userId), ct).ConfigureAwait(false);
            if (member.HasLiveEpisode)
                return Failure(RequestErrorKind.Conflict, "This user already has a live membership episode.");
        }
        ImmutableContentRef? scope = null;
        if (isNewAcceptance && current.GuestProgramIdsManifest is { } offered)
        {
            var programIds = await content.ReadJsonAsync<IReadOnlyList<Uuid>>(realm, offered, ct).ConfigureAwait(false);
            scope = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), GuestScopeSchema, programIds, ct)
                .ConfigureAwait(false);
        }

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
                normalized, request.Token, now, scope)), context, ct).ConfigureAwait(false);
        var result = TenantInvitationResponses.Of(accepted);
        if (!result.IsSuccess)
            return result;

        // The acceptance is durable; the claim of exactly this invitation and generation can now be released.
        // The invitation's own facts, not the request, name the mailbox and generation.
        return await mailboxes.ReleaseAsync(context, request.TenantId, current.EmailAddress!, request.InvitationId,
            current.MailboxGeneration, TenantInvitationMailboxClaim.AcceptedReason, ct).ConfigureAwait(false);
    }

    static TenantInvitation Hydrate(AcceptTenantInvitation request, Uuid logicalId) =>
        new(request.TenantId, request.InvitationId, logicalId);

    static Result Failure(RequestErrorKind kind, string message) => Result.Failure(new RequestError(kind, message));
}

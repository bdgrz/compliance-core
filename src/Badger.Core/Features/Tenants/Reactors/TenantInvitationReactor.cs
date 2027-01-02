using Cntryl.Portia;
using Microsoft.Extensions.Logging;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Rules;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Tenants.Reactors;

public sealed partial class TenantInvitationReactor(IRequestBus bus,
    IImmutableContentStore content, ILogger<TenantInvitationReactor> logger, TenantActivationPolicy? policy = null)
    : IReactor,
      IReactorHandler<TenantInvitationAccepted>
{
    public const string WorkloadName = "TenantInvitation";

    readonly TenantActivationPolicy _policy = policy ?? TenantActivationPolicy.Default;

    public ValueTask<Result> HandleAsync(IReactorContext<TenantInvitationAccepted> context, CancellationToken ct) =>
        _policy.ReactAsync(nameof(TenantInvitationReactor), context.Trigger.TenantId, context.Trigger,
            logger, token => ReactAsync(context, token), ct);

    async ValueTask<Result> ReactAsync(IReactorContext<TenantInvitationAccepted> context, CancellationToken ct)
    {
        var accepted = context.Trigger;
        var invitedByDisplay = accepted.InvitedByDisplay;
        IReadOnlyList<Uuid>? guestPrograms = null;
        DateOnly? guestExpiresOn = null;
        if (accepted.Affiliation == "guest")
        {
            if (accepted.GuestProgramIdsManifest is null || accepted.GuestExpiresOn is not { } expiresOn ||
                accepted.InvitedBy == Uuid.Empty || string.IsNullOrWhiteSpace(invitedByDisplay) ||
                accepted.AcceptedAt == default ||
                DateOnly.FromDateTime(accepted.AcceptedAt.UtcDateTime) > expiresOn)
                throw new InvalidOperationException("A guest acceptance must retain its invited scope and attribution.");
            guestPrograms = await content.ReadJsonAsync<IReadOnlyList<Uuid>>(accepted.TenantId.ToString(),
                accepted.GuestProgramIdsManifest, ct).ConfigureAwait(false);
            if (guestPrograms is not { Count: > 0 })
                throw new InvalidOperationException("A guest acceptance must retain its invited scope and attribution.");
            guestExpiresOn = expiresOn;
        }

        // Member is the authoritative owner of episode admission. If its refusal arrives after the invitation
        // acceptance committed, stop all downstream authority effects; never assign an empty or prior episode.
        var registration = accepted.Metadata.AggregateVersion == TenantInvitation.AcceptanceWithReservationVersion
            ? new RegisterMember(TenantInvitationIds.MemberRegistrationOf(accepted.InvitationId, accepted.TenantId,
                accepted.UserId), accepted.TenantId, accepted.UserId, accepted.Affiliation, guestExpiresOn, guestPrograms)
            : MemberRegistrationEffects.Register(accepted.Metadata.EventId, accepted.TenantId, accepted.UserId,
                accepted.Affiliation, guestExpiresOn, guestPrograms);
        var registered = await bus.SendAsync(registration, context, ct).ConfigureAwait(false);
        if (!registered.IsSuccess && registered.Error == Member.LiveEpisodeConflict)
            return Result.Success;
        if (!registered.IsSuccess)
            throw new ReactionCommandFailedException(registered.Error);
        var episodeId = registration.CommandId;
        if (guestPrograms is not null)
        {
            var assigned = await AssignAsync(context, BuiltInRbac.ViewersTeamId(accepted.TenantId),
                RbacIds.Member(accepted.TenantId, accepted.UserId), episodeId, ct).ConfigureAwait(false);
            if (!assigned.IsSuccess)
                return assigned;
        }

        var memberId = RbacIds.Member(accepted.TenantId, accepted.UserId);
        if (accepted.BuiltInRole is { } role)
        {
            var teamId = BuiltInRbac.TeamIdForRole(accepted.TenantId, role) ??
                throw new InvalidOperationException("The accepted invitation has an unknown built-in role.");
            var reactionOutcome2 = await AssignAsync(context, teamId, memberId, episodeId, ct).ConfigureAwait(false);
            if (!reactionOutcome2.IsSuccess)
                return reactionOutcome2;
        }

        if (accepted.Administrator)
        {
            var reactionOutcome3 = await AssignAsync(context, BuiltInRbac.AdministratorsTeamId(accepted.TenantId), memberId, episodeId, ct)
                .ConfigureAwait(false);
            if (!reactionOutcome3.IsSuccess)
                return reactionOutcome3;
            var reactionOutcome4 = await _policy.SendActivationAsync(bus,
                TenantActivationEffects.Activate(accepted.Metadata.EventId, accepted.TenantId, accepted.UserId, accepted.EmailAddress), context, logger, ct);
            if (!reactionOutcome4.IsSuccess)
                return reactionOutcome4;
        }

        return Result.Success;
    }

    // A user re-invited while already on the team keeps that assignment; the owner reports the exact
    // already-assigned conflict and the rest of the acceptance still applies.
    async ValueTask<Result> AssignAsync(IReactorContext<TenantInvitationAccepted> context, Uuid teamId, Uuid memberId,
        Uuid episodeId, CancellationToken ct)
    {
        var assignment = await bus.SendAsync(TeamMemberEffects.Assign(context.Trigger.TenantId,
            teamId, memberId, episodeId), context, ct).ConfigureAwait(false);
        if (!assignment.IsSuccess && assignment.Error != TeamMember.AlreadyAssignedConflict)
            throw new ReactionCommandFailedException(assignment.Error);
        return Result.Success;
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Assigns an episode-bound team relationship directly; primary continuity belongs to Member and PrimaryOrgAdmins.</summary>
public sealed class AssignTeamMemberHandler(NativeOperationExecutor operations,
    IAggregateReader reader, MemberAuthorityCleanup cleanup,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<AssignTeamMember, AdministratorTransitionResponse>
{
    const string CommandKind = "AssignTeamMember";
    const string CurrentEpisode = "current";

    public async ValueTask<Result<AdministratorTransitionResponse>> HandleAsync(
        IRequestContext<AssignTeamMember> context, CancellationToken ct)
    {
        var request = context.Request;
        var isSystem = RequestActor.IsSystem(context.Actor);
        if (request.OperationId == Uuid.Empty || request.TenantId == Uuid.Empty || request.TeamId == Uuid.Empty ||
            request.MemberId == Uuid.Empty || (request.MemberEpisodeId == Uuid.Empty && !isSystem))
            return Fail(RequestErrorKind.Validation, "A tenant, team, member and member episode are required.");
        if ((request.ExpectedAssignmentRevision < 0 || request.ExpectedAssignmentGeneration < 0) && !isSystem)
            return Fail(RequestErrorKind.Validation, "The expected assignment revision and generation must not be negative.");
        var actor = RegisterMemberHandler.ActorOf(context.Actor);
        if (actor is null)
            return Fail(RequestErrorKind.Forbidden, "The caller identity is not recognized.");

        var member = await reader.HydrateAsync(Member.ForVerification(request.TenantId, request.MemberId), ct)
            .ConfigureAwait(false);
        var provenance = Provenance(request, actor, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var prior = await reader.HydrateAsync(Owner(request, request.OperationId), ct).ConfigureAwait(false);
        var decision = prior.Acceptance.Decide(binding);
        var replay = decision != NativeAcceptanceDecision.None;
        var episodeId = request.MemberEpisodeId == Uuid.Empty ? member.MembershipEpisodeId : request.MemberEpisodeId;

        if (!replay && prior.IsAssigned && prior.MembershipEpisodeId != member.MembershipEpisodeId)
        {
            var settled = await cleanup.ReconcileTeamAssignmentAsync(context, request, prior.MembershipEpisodeId,
                prior.AssignmentEventId, prior.AssignmentPosition, ct).ConfigureAwait(false);
            if (!settled.IsSuccess)
                return Result<AdministratorTransitionResponse>.Failure(settled.Error!);
        }

        var accepted = await operations.ExecuteAsync(new NativeOperation<TeamMember>(binding,
            () => Owner(request, request.OperationId), owner => owner.Acceptance,
            (owner, token) => PrepareAsync(owner, request, member, episodeId, provenance.AcceptedAt, token),
            (TeamMember owner, ImmutableContentRef response) => owner.Assign(provenance, response, episodeId, request.ExpectedAssignmentRevision,
                request.ExpectedAssignmentGeneration)), context, ct).ConfigureAwait(false);
        var result = await TeamMemberResponses.ReadAsync(content, request.TenantId.ToString(), accepted, ct)
            .ConfigureAwait(false);
        if (!result.IsSuccess || accepted.Value is not AcceptedAppendResult.Committed)
            return result;

        return await VerifyMemberEpisodeAsync(context, request, episodeId, result, ct).ConfigureAwait(false);
    }

    /// <summary>
    ///     After the assignment commits the member must still be on the episode it was bound to; otherwise the
    ///     assignment is a retired relationship and is compensated.
    /// </summary>
    async ValueTask<Result<AdministratorTransitionResponse>> VerifyMemberEpisodeAsync(
        IRequestContext<AssignTeamMember> context, AssignTeamMember request, Uuid episodeId,
        Result<AdministratorTransitionResponse> done, CancellationToken ct)
    {
        var currentMember = await reader.HydrateAsync(Member.ForVerification(request.TenantId,
            request.MemberId), ct).ConfigureAwait(false);
        if (currentMember.IsRegistered && currentMember.MembershipEpisodeId == episodeId)
            return done;

        var assignment = await reader.HydrateAsync(Owner(request, Uuid.Empty), ct).ConfigureAwait(false);
        var compensated = await cleanup.ReconcileTeamAssignmentAsync(context, request, episodeId,
            assignment.AssignmentEventId, assignment.AssignmentPosition, ct).ConfigureAwait(false);
        if (!compensated.IsSuccess)
            return Result<AdministratorTransitionResponse>.Failure(compensated.Error!);
        // The assignment was accepted before its episode ended. Cleanup closes that relationship;
        // it must not replace the frozen acceptance with a different response on the first attempt.
        return done;
    }

    async ValueTask<Result<FirstResponseDescriptor>> PrepareAsync(TeamMember owner, AssignTeamMember request, Member member,
        Uuid episodeId, DateTimeOffset acceptedAt, CancellationToken ct)
    {
        if (!member.IsRegistered)
            return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The tenant member was not found."));
        if (member.MembershipEpisodeId != episodeId)
            return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The member is on a different membership episode."));
        var prepared = owner.PrepareAssign(episodeId, request.ExpectedAssignmentRevision,
            request.ExpectedAssignmentGeneration);
        if (!prepared.IsSuccess)
            return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
        return Result<FirstResponseDescriptor>.Success(await TeamMemberResponses.FreezeCompletedAsync(content,
            request.TenantId.ToString(), request.OperationId, acceptedAt, ct).ConfigureAwait(false));
    }

    /// <summary>The provenance an assignment carries; the binding of a retry is derived from it.</summary>
    internal static OperationProvenance Provenance(AssignTeamMember request, ActorReference actor,
        DateTimeOffset acceptedAt) =>
        Owner(request, Uuid.Empty).Provenance(request.OperationId, CommandKind, actor,
            request.MemberEpisodeId == Uuid.Empty ? CurrentEpisode : request.MemberEpisodeId.ToString(),
            request.ExpectedAssignmentRevision >= 0 ? (ulong)request.ExpectedAssignmentRevision : null,
            AuthoredIntentDigest.Compute(request), acceptedAt);

    static TeamMember Owner(AssignTeamMember request, Uuid selectedCommandId) =>
        new(request.TenantId, request.TeamId, request.MemberId, selectedCommandId);

    static Result<AdministratorTransitionResponse> Fail(RequestErrorKind kind, string message) =>
        Result<AdministratorTransitionResponse>.Failure(new RequestError(kind, message));
}

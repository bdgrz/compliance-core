using Cntryl.Portia;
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
using Badger.Features.Evaluations.Rules;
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
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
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
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
using Badger.Features.AccessControl.Handlers;
namespace Badger.Tests.Testing;

/// <summary>
///     Removes a team member. A non-administrator team is a direct native operation on the team-member owner and
///     never reads the tenant manager guard; removal from the built-in Administrators team is route-determined and
///     appends a guard fact first, withdrawing the member's availability before the administrator transition
///     process removes the assignment.
/// </summary>
sealed class HistoricalRemoveTeamMemberHandler(NativeOperationExecutor operations,
    AdministratorTransitionAdmission admissions, IAggregateReader reader, IImmutableContentStore content,
    TimeProvider clock)
    : IRequestHandler<RemoveTeamMember, AdministratorTransitionResponse>
{
    const string CommandKind = "RemoveTeamMember";
    const string CurrentEpisode = "current";

    public async ValueTask<Result<AdministratorTransitionResponse>> HandleAsync(
        IRequestContext<RemoveTeamMember> context, CancellationToken ct)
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

        var provenance = Provenance(request, actor, clock.GetUtcNow());
        if (request.TeamId == BuiltInRbac.AdministratorsTeamId(request.TenantId))
            return await RemoveAdministratorAsync(context, request, actor, ct).ConfigureAwait(false);

        var binding = AcceptedOperationBinding.Of(provenance);
        var accepted = await operations.ExecuteAsync(new NativeOperation<TeamMember>(binding,
            () => Owner(request, request.OperationId), owner => owner.Acceptance,
            (owner, token) => PrepareAsync(owner, request, provenance.AcceptedAt, token),
            (TeamMember owner, ImmutableContentRef response) => owner.Remove(provenance, response, request.MemberEpisodeId,
                request.ExpectedAssignmentRevision, request.ExpectedAssignmentGeneration)), context, ct)
            .ConfigureAwait(false);
        return await TeamMemberResponses.ReadAsync(content, request.TenantId.ToString(), accepted, ct)
            .ConfigureAwait(false);
    }

    async ValueTask<Result<AdministratorTransitionResponse>> RemoveAdministratorAsync(
        IRequestContext<RemoveTeamMember> context, RemoveTeamMember request, ActorReference actor, CancellationToken ct)
    {
        var assignment = await reader.HydrateAsync(Owner(request, Uuid.Empty), ct).ConfigureAwait(false);
        var episodeId = request.MemberEpisodeId == Uuid.Empty ? assignment.MembershipEpisodeId : request.MemberEpisodeId;
        var admission = new AdministratorAdmission(request.OperationId, request.TenantId, AdministratorCommandKinds.Remove,
            actor, AuthoredIntentDigest.Compute(request), clock.GetUtcNow(), request.MemberId, episodeId,
            assignment.Stream, assignment.Id, request.ExpectedAssignmentRevision, guard =>
            {
                if (episodeId == Uuid.Empty)
                    return Result<AdministratorSourceBinding>.Failure(new RequestError(RequestErrorKind.NotFound,
                        "The member is not on this team."));
                var unfinished = AdministratorAdmissions.Unfinished(guard, episodeId, false, static _ => false);
                if (!unfinished.IsSuccess)
                    return Result<AdministratorSourceBinding>.Failure(unfinished.Error!);
                var prepared = assignment.PrepareRemove(episodeId, request.ExpectedAssignmentRevision,
                    request.ExpectedAssignmentGeneration);
                return prepared.IsSuccess
                    ? Result<AdministratorSourceBinding>.Success(new AdministratorSourceBinding(0,
                        assignment.AssignmentGeneration, assignment.AssignmentRevision, null))
                    : Result<AdministratorSourceBinding>.Failure(prepared.Error!);
            }, ResolveCurrentEpisode: request.MemberEpisodeId == Uuid.Empty);
        return await admissions.AdmitAsync(context, admission, ct).ConfigureAwait(false);
    }

    async ValueTask<Result<FirstResponseDescriptor>> PrepareAsync(TeamMember owner, RemoveTeamMember request,
        DateTimeOffset acceptedAt, CancellationToken ct)
    {
        var prepared = owner.PrepareRemove(request.MemberEpisodeId, request.ExpectedAssignmentRevision,
            request.ExpectedAssignmentGeneration);
        if (!prepared.IsSuccess)
            return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
        return Result<FirstResponseDescriptor>.Success(await TeamMemberResponses.FreezeCompletedAsync(content,
            request.TenantId.ToString(), request.OperationId, acceptedAt, ct).ConfigureAwait(false));
    }

    /// <summary>The provenance a removal carries; the binding of a retry is derived from it.</summary>
    internal static OperationProvenance Provenance(RemoveTeamMember request, ActorReference actor,
        DateTimeOffset acceptedAt) =>
        Owner(request, Uuid.Empty).Provenance(request.OperationId, CommandKind, actor,
            request.MemberEpisodeId == Uuid.Empty ? CurrentEpisode : request.MemberEpisodeId.ToString(),
            request.ExpectedAssignmentRevision >= 0 ? (ulong?)request.ExpectedAssignmentRevision : null,
            AuthoredIntentDigest.Compute(request), acceptedAt);

    static TeamMember Owner(RemoveTeamMember request, Uuid selectedCommandId) =>
        new(request.TenantId, request.TeamId, request.MemberId, selectedCommandId);

    static Result<AdministratorTransitionResponse> Fail(RequestErrorKind kind, string message) =>
        Result<AdministratorTransitionResponse>.Failure(new RequestError(kind, message));
}

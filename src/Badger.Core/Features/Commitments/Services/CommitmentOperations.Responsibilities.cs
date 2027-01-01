using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Responsibilities.Events;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.Commitments.Services;

public sealed partial class CommitmentOperations
{
    public ValueTask<Result> AssignResponsibilityAsync(IRequestContext<AssignResponsibility> context,
        ITenantMembershipDirectoryReader memberships, IResponsibilityScopeValidator scopes, CancellationToken ct)
    {
        var request = context.Request;
        var proofs = new List<SeparationOfDutiesWaiverProof>();
        var memberId = Uuid.Empty;
        return ExecuteUnitAsync(context, request.TenantId, null, request.RecordId, request.CommandId,
            nameof(AssignResponsibility), request.ScopeRevision,
            async (snapshot, actor, at, token) =>
            {
                if (!snapshot.IsCurrentResponsibilityScope(request.Scope))
                    return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                        "Responsibilities must target the current exact pending commitment revision."));
                var valid = await scopes.ValidateAsync(request.TenantId, request.Scope, token).ConfigureAwait(false);
                if (!valid.IsSuccess)
                    return valid;
                var member = await memberships.GetAsync(request.TenantId.ToString(), request.MemberUserId, token)
                    .ConfigureAwait(false);
                if (member is null || member.IsSuspended || member.Affiliation == "firm_staff")
                    return Result.Failure(new RequestError(RequestErrorKind.Validation,
                        "The responsibility assignee must be an active tenant member."));
                memberId = RbacIds.Member(request.TenantId, request.MemberUserId);
                var proposed = new ResponsibilityAssignmentView(request.TenantId, request.CommandId, memberId,
                    request.Type, request.Scope, at, actor.MemberId, request.EffectiveFrom, request.EffectiveUntil,
                    null, Uuid.Empty, []);
                var actions = ResponsibilityConflictPolicy.FindConflicts(snapshot.GetResponsibilitySet(request.Scope)
                    .ReadAssignments(), proposed).Select(value => value.WaiverAction).Distinct(StringComparer.Ordinal).ToArray();
                proofs.Clear();
                if (actions.Length == 0 && request.SeparationOfDutiesWaiverIds is { Count: > 0 })
                    return Result.Failure(new RequestError(RequestErrorKind.Validation,
                        "A responsibility assignment can reference only waivers that authorize its current conflicts."));
                foreach (var id in request.SeparationOfDutiesWaiverIds ?? [])
                {
                    SeparationOfDutiesWaiverProof? accepted = null;
                    foreach (var action in actions)
                    {
                        var proof = await ResolveWaiverAsync(request.TenantId, id, memberId, request.RecordId,
                            request.VersionId, request.ScopeRevision, action, at, token).ConfigureAwait(false);
                        if (proof.IsSuccess)
                        {
                            accepted = proof.Value;
                            break;
                        }
                        if (proof.Error!.IsTransient)
                            return Result.Failure(proof.Error);
                    }
                    if (accepted is null)
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The responsibility requires an approved, active exact-scope waiver."));
                    proofs.Add(accepted);
                }
                // Preserve the source membership recheck after proof preparation.
                var current = await Sources.HydrateAsync(new Member(request.TenantId, request.MemberUserId), token)
                    .ConfigureAwait(false);
                return current.IsRegistered && !current.IsSuspended && current.Affiliation != "firm_staff"
                    ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Validation,
                        "The responsibility assignee must be an active tenant member."));
            },
            (rules, actor, at) => Outcome(rules.AssignResponsibility(request.Scope, request.CommandId,
                memberId, request.Type, actor.MemberId, actor.Display, at, request.EffectiveFrom,
                request.EffectiveUntil, proofs)), null, () => proofs, ct);
    }

    public ValueTask<Result> RevokeResponsibilityAsync(IRequestContext<RevokeResponsibility> context,
        IResponsibilityScopeValidator scopes, CancellationToken ct)
    {
        var request = context.Request;
        return ExecuteUnitAsync(context, request.TenantId, null, request.RecordId, request.CommandId,
            nameof(RevokeResponsibility), request.ScopeRevision,
            async (snapshot, actor, at, token) => !snapshot.IsCurrentResponsibilityScope(request.Scope)
                ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "Responsibilities must target the current exact pending commitment revision."))
                : await scopes.ValidateAsync(request.TenantId, request.Scope, token).ConfigureAwait(false),
            (rules, actor, at) => Outcome(rules.RevokeResponsibility(request.Scope, request.AssignmentId,
                actor.MemberId, actor.Display, at, request.Reason)),
            (rules, actor, at) => new ResponsibilityRevoked(request.TenantId, request.AssignmentId,
                request.Scope, actor.MemberId, at, request.Reason.Trim(), actor.Display)
            { StoredActor = actor.Snapshot }, null, ct);
    }
}

using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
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
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Services;

/// <summary>Checks shared by the guard-first administrator routes.</summary>
static class AdministratorAdmissions
{
    /// <summary>The error a route reports while another change to the same source owner of the episode is unfinished.</summary>
    public static RequestError InProgress { get; } = new(RequestErrorKind.Conflict,
        "Another change to this member is in progress.", true);

    /// <summary>The acting member of a Bdgrz user, as the durable actor of the admitted operation.</summary>
    public static ActorReference? MemberActor(ClaimsPrincipal actor, Uuid tenantId)
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(actor, out var userId))
            return null;
        return ActorReference.ForMember(RbacIds.Member(tenantId, userId), UserIdentityClaims.BdgrzDisplay(actor, userId));
    }

    /// <summary>
    ///     Fails transiently while an unfinished operation of the episode lands on the same source owner and the new
    ///     one cannot wait behind it. <paramref name="allowedBehind" /> names the pending operations it may follow.
    /// </summary>
    public static Result Unfinished(TenantManagerGuard guard, Uuid episode, bool memberOwned,
        Func<PendingTransition, bool> allowedBehind) =>
        guard.PendingFor(episode).Any(pending =>
            (memberOwned ? pending.OwnedByMember : pending.OwnedByAssignment) && !allowedBehind(pending))
            ? Result.Failure(InProgress)
            : Result.Success;
}

using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Programs.Authorizers;
using Badger.Features.Operations.Models;
namespace Badger.Features.Operations.Models;

/// <summary>The acting tenant member for operations writes, already admitted by program authorization.</summary>
readonly record struct OperationsActor(Uuid UserId, Uuid MemberId, string Display)
{
    public static OperationsActor From(ClaimsPrincipal actor, Uuid tenantId)
    {
        var userId = UserIdentityClaims.TryGetBdgrzSubject(actor, out var subject)
            ? subject
            : throw new InvalidOperationException("ProgramManagementAuthorizer must reject this actor.");
        return new OperationsActor(userId, RbacIds.Member(tenantId, userId),
            UserIdentityClaims.BdgrzDisplay(actor, userId));
    }
}

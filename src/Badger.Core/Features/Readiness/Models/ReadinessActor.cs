using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Programs.Authorizers;
namespace Badger.Features.Readiness.Models;

/// <summary>The acting tenant member behind a readiness command the program authorizer admitted.</summary>
readonly record struct ReadinessActor(Uuid MemberId, string Display)
{
    public static ReadinessActor From(IRequestContext context, Uuid tenantId)
    {
        ArgumentNullException.ThrowIfNull(context);
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("ProgramManagementAuthorizer must reject this actor.");
        return new ReadinessActor(RbacIds.Member(tenantId, userId),
            UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
    }
}

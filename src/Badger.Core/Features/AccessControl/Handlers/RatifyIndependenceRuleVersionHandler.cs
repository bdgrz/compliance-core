using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessControl.Handlers;

sealed class RatifyIndependenceRuleVersionHandler(IndependenceRuleRatificationOperations operations,
    ProfessionalDutyAuthorityReader duties)
    : IRequestHandler<RatifyIndependenceRuleVersion, IndependenceRuleRatificationView>
{
    public async ValueTask<Result<IndependenceRuleRatificationView>> HandleAsync(IRequestContext<RatifyIndependenceRuleVersion> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.ExpectedRevision < 0)
            return Result<IndependenceRuleRatificationView>.Failure(new RequestError(RequestErrorKind.Validation,
                "Ratification requires its command identity and exact authored catalog revision."));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            throw new InvalidOperationException("IndependenceRuleRatificationAuthorizer must reject this actor.");
        // Current professional authority is required even for an original historical response.
        var currentDuty = await duties.ReadCurrentAsync(userId, FirmProfessionalDuty.RuleRatifier, null, ct).ConfigureAwait(false);
        if (currentDuty is null)
            return Result<IndependenceRuleRatificationView>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "The actor no longer has a current rule-ratifier designation."));
        var actor = ActorReference.ForFirmStaff(userId, UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
        return await operations.RatifyAsync(context, currentDuty, actor, ct).ConfigureAwait(false);
    }
}

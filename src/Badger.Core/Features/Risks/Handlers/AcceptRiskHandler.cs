using Badger.Features.AccessControl.Services;
using Badger.Features.Risks.Models;
using Cntryl.Portia;
using Badger.Features.Independence.Contracts;
using Badger.Features.Risks.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Readers;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Risks.Handlers;

public sealed class AcceptRiskHandler(RiskEvaluationOperations operations, IAccessGrantPermissionAuthorizer permissions,
    RiskGovernanceReader governance, ISeparationOfDutiesWaiverProofResolver waivers,
    IAccessGrantRolePermissionAuthorizer rolePermissions) : IRequestHandler<AcceptRisk, OperationAcceptedResponse>
{
    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(IRequestContext<AcceptRisk> context, CancellationToken ct)
    {
        if (context.Request.ApproverAuthority == "compliance_lead")
        {
            var actor = RiskActor.From(context.Actor, context.Request.TenantId);
            if (!await rolePermissions.IsAllowedAsRoleAsync(context.Request.TenantId, actor.UserId, actor.MemberId,
                    context.Request.ProgramId, BuiltInRbac.ComplianceManagementRoleId(context.Request.TenantId),
                    "program.manage", ct).ConfigureAwait(false))
                return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "Within-appetite acceptance requires a current Compliance Lead grant for this program."));
        }
        return await operations.AcceptAsync(context, permissions, governance, waivers, ct).ConfigureAwait(false);
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Operations.Handlers;

/// <summary>Native close approval over an exact ready reconciliation, with current executive authorization before replay.</summary>
public sealed class ApproveTypeIIPeriodCloseHandler(TypeIIPeriodOperations operations,
    ManagementExecutiveAuthority executiveAuthority) : IRequestHandler<ApproveTypeIIPeriodClose, UnitResult>
{
    public async ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<ApproveTypeIIPeriodClose> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId, out var member, out var display) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var user))
            return Result<UnitResult>.Failure(new RequestError(RequestErrorKind.Forbidden, "Close approval requires a personal HTTP actor."));
        var role = await executiveAuthority.ResolveExecutiveRoleAsync(request.TenantId, request.ProgramId, user, member, ct).ConfigureAwait(false);
        if (role is null)
            return Result<UnitResult>.Failure(new RequestError(RequestErrorKind.Forbidden, "Close approval requires current program-scoped CEO or CISO authority."));
        return await operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.PeriodId, request.CommandId,
            nameof(ApproveTypeIIPeriodClose), request.ExpectedRevision, (snapshot, operation, _) => ValueTask.FromResult(
                TypeIIPeriodOperations.Outcome(snapshot.Rules.ApproveClose(request.ExpectedRevision, request.AcknowledgedMaterialItemIds,
                    request.Rationale, member, role, display, operation.AcceptedAt))), ct).ConfigureAwait(false);
    }
}

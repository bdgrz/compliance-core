using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
namespace Badger.Features.AccessControl.Handlers;

public sealed class ApproveSeparationOfDutiesWaiverHandler(IAggregateExecutor executor,
    TimeProvider clock) : IRequestHandler<ApproveSeparationOfDutiesWaiver, SeparationOfDutiesWaiverView>
{
    public ValueTask<Result<SeparationOfDutiesWaiverView>> HandleAsync(
        IRequestContext<ApproveSeparationOfDutiesWaiver> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return ValueTask.FromResult(Result<SeparationOfDutiesWaiverView>.Failure(
                new RequestError(RequestErrorKind.Forbidden,
                    "Waiver approval requires personal HTTP submission.")));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var approverUserId))
            return ValueTask.FromResult(Result<SeparationOfDutiesWaiverView>.Failure(
                new RequestError(RequestErrorKind.Unauthorized,
                    "Waiver administration requires a Bdgrz user identity.")));
        var request = context.Request;
        var memberId = RbacIds.Member(request.TenantId, approverUserId);
        var display = UserIdentityClaims.BdgrzDisplay(context.Actor, approverUserId);
        var now = clock.GetUtcNow();
        return executor.ExecuteAsync(new SeparationOfDutiesWaiver(request.TenantId, request.WaiverId),
            waiver =>
            {
                var failure = waiver.Approve(memberId, display, now);
                return failure is null
                    ? AggregateOutcome.Commit(Result<SeparationOfDutiesWaiverView>.Success(
                        waiver.ToView(now)))
                    : CommandFailureRequestAdapter.ToOutcome<SeparationOfDutiesWaiverView>(
                        failure, default!);
            }, context, ct);
    }
}

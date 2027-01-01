using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Providers.Handlers;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
namespace Badger.Features.Workforce.Handlers;

public sealed class ReconcileWorkforceSourceObservationHandler(IAggregateExecutor executor,
    IAggregateReader reader, WorkforceSourceTargets targets, TimeProvider clock, IPermissionAuthorizer permissions)
    : IRequestHandler<ReconcileWorkforceSourceObservation>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ReconcileWorkforceSourceObservation> context,
        CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Workforce decision requires a personal HTTP invocation."));
        var request = context.Request;
        var source = await reader.HydrateAsync(new WorkforceSourceObservation(request.TenantId,
            request.ObservationId), ct).ConfigureAwait(false);
        if (source.Observation is not { } observed)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The source observation was not found."));
        var access = await WorkforceSourceComparisonAccess.CheckAsync(permissions, request.TenantId,
            context.Actor, observed.TargetKind == "work_relationship", ct).ConfigureAwait(false);
        if (!access.IsSuccess)
            return access;
        var target = source.Decision is not null
            ? Result<WorkforceSourceTarget>.Success(new WorkforceSourceTarget(source.Decision.TargetRevision, observed.Facts))
            : await targets.GetAsync(request.TenantId, observed.TargetKind, observed.TargetId, ct).ConfigureAwait(false);
        if (!target.IsSuccess)
            return Result.Failure(target.Error);
        return await executor.ExecuteAsync(new WorkforceSourceObservation(request.TenantId, request.ObservationId),
            observation => CommandFailureRequestAdapter.ToOutcome(observation.Reconcile(request.ExpectedRevision,
                request.ExpectedTargetRevision, target.Value.Revision, target.Value.Facts, request.Outcome,
                request.Note, WorkforceActor.From(context), clock.GetUtcNow())), context, ct).ConfigureAwait(false);
    }
}

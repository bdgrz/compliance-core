using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Workforce.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Providers.Handlers;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Authorizers;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
namespace Badger.Features.Workforce.Handlers;

public sealed class GetWorkforceSourceObservationHandler(WorkforceSourceReadConsistency consistency,
    WorkforceSourceTargets targets, IPermissionAuthorizer permissions)
    : IRequestHandler<GetWorkforceSourceObservation, WorkforceSourceView>
{
    public async ValueTask<Result<WorkforceSourceView>> HandleAsync(
        IRequestContext<GetWorkforceSourceObservation> context, CancellationToken ct)
    {
        var request = context.Request;
        var source = await consistency.GetAsync(request.TenantId, request.ObservationId, request.MinimumRevision, ct)
            .ConfigureAwait(false);
        if (!source.IsSuccess)
            return source;
        var view = source.Value;
        var target = await targets.GetAsync(request.TenantId, view.TargetKind, view.TargetId, ct).ConfigureAwait(false);
        if (!target.IsSuccess)
            return Result<WorkforceSourceView>.Failure(target.Error);
        view = view with
        {
            CurrentTargetRevision = target.Value.Revision,
            AcceptedForCurrentRevision = view.Decision?.Outcome == "accepted" &&
                                         view.Decision.TargetRevision == target.Value.Revision,
        };
        if (view.Facts.WorkRelationship is not null)
        {
            var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
                ? subject : throw new InvalidOperationException("WorkforceAuthorizer must reject this actor.");
            var manager = await FieldRestrictions.ForActorAsync(permissions, request.TenantId, userId,
                FieldClasses.WorkforceManagerChain, ct).ConfigureAwait(false);
            var reason = await FieldRestrictions.ForActorAsync(permissions, request.TenantId, userId,
                FieldClasses.WorkforcePersonalDetails, ct).ConfigureAwait(false);
            view = WorkforceSourceRedaction.Apply(view, manager.CanRead, reason.CanRead);
        }
        return Result<WorkforceSourceView>.Success(view);
    }
}

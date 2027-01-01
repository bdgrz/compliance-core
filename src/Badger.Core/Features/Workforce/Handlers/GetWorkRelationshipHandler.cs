using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Workforce.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Authorizers;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
namespace Badger.Features.Workforce.Handlers;

/// <summary>
///     Returns one work relationship, disclosing the restricted manager chain only to an actor with
///     the <c>workforce.manager_chain</c> field grant (M0-D06).
/// </summary>
public sealed class GetWorkRelationshipHandler(WorkRelationshipReadConsistency consistency,
    IPermissionAuthorizer permissions, WorkRelationshipSponsorship sponsorship)
    : IRequestHandler<GetWorkRelationship, WorkRelationshipView>
{
    public async ValueTask<Result<WorkRelationshipView>> HandleAsync(
        IRequestContext<GetWorkRelationship> context, CancellationToken ct)
    {
        var request = context.Request;
        var view = await consistency.GetAsync(request.TenantId, request.RelationshipId,
            request.MinimumRevision, ct).ConfigureAwait(false);
        if (!view.IsSuccess)
            return view;
        var evaluated = await sponsorship.EvaluateAsync(request.TenantId, [view.Value], ct).ConfigureAwait(false);
        if (!evaluated.IsSuccess)
            return Result<WorkRelationshipView>.Failure(evaluated.Error);
        view = Result<WorkRelationshipView>.Success(evaluated.Value[0]);
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("WorkforceAuthorizer must reject this actor.");
        var managerChain = await FieldRestrictions.ForActorAsync(permissions, request.TenantId,
            userId, FieldClasses.WorkforceManagerChain, ct).ConfigureAwait(false);
        var personalDetails = await FieldRestrictions.ForActorAsync(permissions, request.TenantId,
            userId, FieldClasses.WorkforcePersonalDetails, ct).ConfigureAwait(false);
        return Result<WorkRelationshipView>.Success(view.Value with
        {
            ManagerPersonId = managerChain.CanRead ? view.Value.ManagerPersonId : null,
            EmploymentStatusReason = personalDetails.CanRead
                ? view.Value.EmploymentStatusReason
                : null,
            RestrictedFieldsRedacted = view.Value.RestrictedFieldsRedacted ||
                !managerChain.CanRead || !personalDetails.CanRead,
        });
    }
}

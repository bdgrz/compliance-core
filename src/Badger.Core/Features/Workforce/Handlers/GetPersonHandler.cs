using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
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
using Badger.Features.Workforce.Authorizers;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
namespace Badger.Features.Workforce.Handlers;

public sealed class GetPersonHandler(PersonReadConsistency consistency,
    IPermissionAuthorizer permissions)
    : IRequestHandler<GetPerson, PersonView>
{
    public async ValueTask<Result<PersonView>> HandleAsync(IRequestContext<GetPerson> context,
        CancellationToken ct) =>
        await GetAndRedactAsync(context, ct).ConfigureAwait(false);

    async ValueTask<Result<PersonView>> GetAndRedactAsync(IRequestContext<GetPerson> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var view = await consistency.GetAsync(request.TenantId, request.PersonId,
            request.MinimumRevision, ct).ConfigureAwait(false);
        if (!view.IsSuccess)
            return view;
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("WorkforceAuthorizer must reject this actor.");
        var personalDetails = await FieldRestrictions.ForActorAsync(permissions, request.TenantId,
            userId, FieldClasses.WorkforcePersonalDetails, ct).ConfigureAwait(false);
        return personalDetails.CanRead
            ? view
            : Result<PersonView>.Success(view.Value with
            {
                PersonalContact = null,
                RestrictedFieldsRedacted = true,
            });
    }
}

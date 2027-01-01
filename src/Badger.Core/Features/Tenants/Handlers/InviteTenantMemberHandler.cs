using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Kernel.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Tenants.Handlers;

public sealed class InviteTenantMemberHandler(TenantInvitationAdmission admission, IAggregateReader reader)
    : IRequestHandler<InviteTenantMember>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<InviteTenantMember> context, CancellationToken ct)
    {
        var request = context.Request;
        var tenant = await reader.HydrateAsync(new Tenant(request.TenantId), ct).ConfigureAwait(false);
        if (!tenant.IsRegistered)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The tenant does not exist."));

        var invitedBy = RequestActor.IsSystem(context.Actor)
            ? tenant.OperatorUserId
            : UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId)
                ? userId
                : Uuid.Empty;
        return await admission.AdmitAsync(context, request.InvitationId, request.TenantId, nameof(InviteTenantMember),
            AuthoredIntentDigest.Compute(request), TenantInvitationTerms.ForMember(request.EmailAddress,
                request.Affiliation, request.Administrator, null, invitedBy), ct).ConfigureAwait(false);
    }
}

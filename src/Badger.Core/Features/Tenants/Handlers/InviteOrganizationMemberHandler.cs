using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Tenants.Handlers;

public sealed class InviteOrganizationMemberHandler(TenantInvitationAdmission admission)
    : IRequestHandler<InviteOrganizationMember>
{
    public ValueTask<Result> HandleAsync(IRequestContext<InviteOrganizationMember> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return ValueTask.FromResult(Result.Failure(new RequestError(
                RequestErrorKind.Unauthorized, "Member invitations require a Bdgrz user identity.")));
        return admission.AdmitAsync(context, request.InvitationId, request.TenantId, nameof(InviteOrganizationMember),
            AuthoredIntentDigest.Compute(request), TenantInvitationTerms.ForMember(request.EmailAddress,
                "client_personnel", false, request.BuiltInRole, userId), ct);
    }
}

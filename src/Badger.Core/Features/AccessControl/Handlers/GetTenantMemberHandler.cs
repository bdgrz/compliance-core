using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Queries;
using Badger.Features.Tenants.Readers;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class GetTenantMemberHandler(ITenantMembershipDirectoryReader memberships,
    IEmailAddressDirectoryReader? emails = null, IUserDisplayNameReader? profiles = null,
    IPersonMemberDisplayReader? people = null)
    : IRequestHandler<GetTenantMember, TenantMembershipView>
{
    public async ValueTask<Result<TenantMembershipView>> HandleAsync(
        IRequestContext<GetTenantMember> context, CancellationToken ct)
    {
        var request = context.Request;
        var membership = await memberships.GetAsync(request.TenantId.ToString(), request.UserId, ct)
            .ConfigureAwait(false);
        return membership is null || membership.TenantId != request.TenantId
            ? Result<TenantMembershipView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The tenant member was not found."))
            : Result<TenantMembershipView>.Success(
                await MemberPresentationEnrichment.WithMemberAsync(emails, membership, ct,
                    profiles, people).ConfigureAwait(false));
    }
}

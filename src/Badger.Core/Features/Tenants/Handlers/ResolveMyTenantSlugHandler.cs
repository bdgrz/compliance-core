using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.Tenants.Handlers;

public sealed class ResolveMyTenantSlugHandler(IAggregateReader reader,
    ITenantMembershipDirectoryReader memberships, TimeProvider? clock = null)
    : IRequestHandler<ResolveMyTenantSlug, TenantSlugResolution>
{
    public async ValueTask<Result<TenantSlugResolution>> HandleAsync(
        IRequestContext<ResolveMyTenantSlug> context, CancellationToken ct)
    {
        if (!TenantSlugs.TryNormalize(context.Request.Slug, out var slug))
            return NotFound();
        var actorId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId)
            ? userId
            : throw new InvalidOperationException("ResolveMyTenantSlugAuthorizer must reject this actor.");
        var reservation = await reader.HydrateAsync(new TenantSlug(slug), ct).ConfigureAwait(false);
        if (reservation.OwningTenantId is not { } tenantId ||
            !await memberships.IsMemberAsync(tenantId.ToString(), actorId, ct).ConfigureAwait(false))
            return NotFound();

        var tenant = await reader.HydrateAsync(new Tenant(tenantId), ct).ConfigureAwait(false);
        if (!tenant.IsActive || tenant.CurrentSlug is not { } currentSlug)
            return NotFound();
        // Read member source state after tenant metadata so a suspension that commits during
        // resolution still blocks disclosure of the current slug or redirect relationship.
        var member = await reader.HydrateAsync(new Member(tenantId, actorId), ct)
            .ConfigureAwait(false);
        var asOfDate = DateOnly.FromDateTime((clock ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        if (!member.IsAccessEligibleOn(asOfDate))
            return NotFound();
        return Result<TenantSlugResolution>.Success(
            new TenantSlugResolution(tenantId, currentSlug, currentSlug != slug));
    }

    static Result<TenantSlugResolution> NotFound() =>
        Result<TenantSlugResolution>.Failure(new RequestError(RequestErrorKind.NotFound,
            "The organization was not found."));
}

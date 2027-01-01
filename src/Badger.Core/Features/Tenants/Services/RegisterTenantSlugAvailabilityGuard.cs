using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
namespace Badger.Features.Tenants.Services;

/// <summary>
///     Rejects an obviously-occupied slug before a tenant is created, so the RBAC bootstrap and
///     owner-registration reactors <see cref="Tenant" /> triggers on <c>TenantRegistered</c> never
///     fire for a registration the slug claim would reject anyway. Not authoritative: the slug can
///     still be claimed by another registration between this read and
///     <see cref="TenantSlug.Register" />, which is what actually decides ownership and drives
///     <see cref="Tenant" /> through its pending/confirmed/rejected slug states.
/// </summary>
sealed class RegisterTenantSlugAvailabilityGuard(IAggregateReader reader) : IRequestGuard<RegisterTenant>
{
    public async ValueTask<Result> GuardAsync(IRequestContext<RegisterTenant> context, CancellationToken ct)
    {
        if (!TenantSlugs.TryNormalize(context.Request.Slug, out var slug))
            return Result.Success; // Tenant.Register produces the authoritative validation error.

        // Accepted creation is bound to the original tenant identity. A retry must reach that owner even
        // after its initial slug was rejected or changed; the owner rejects changed registration intent.
        if ((await reader.HydrateAsync(new Tenant(context.Request.TenantId), ct).ConfigureAwait(false)).IsRegistered)
            return Result.Success;

        var tenantSlug = await reader.HydrateAsync(new TenantSlug(slug), ct).ConfigureAwait(false);
        return tenantSlug.IsAvailableFor(context.Request.TenantId)
            ? Result.Success
            : Result.Failure(new RequestError(
                RequestErrorKind.Conflict,
                "That tenant slug is already registered."));
    }
}

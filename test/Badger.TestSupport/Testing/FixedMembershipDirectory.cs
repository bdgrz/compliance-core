using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
namespace Badger.Tests.Testing;

/// <summary>Reports every actor as a member with one affiliation, or none as members.</summary>
sealed class FixedMembershipDirectory(bool member, string affiliation = "client_personnel",
    bool isSuspended = false, bool isDeprovisioned = false, DateOnly? membershipExpiresOn = null)
    : ITenantMembershipDirectoryReader
{
    public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId,
        CancellationToken ct = default) => ValueTask.FromResult<TenantMembershipView?>(member
        ? new TenantMembershipView(userId, Uuid.Parse(tenantId, CultureInfo.InvariantCulture),
            affiliation, IsSuspended: isSuspended, IsDeprovisioned: isDeprovisioned,
            MembershipExpiresOn: membershipExpiresOn)
        : null);

    public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId,
        CancellationToken ct = default) =>
        ValueTask.FromResult(member && !isSuspended && !isDeprovisioned &&
            (membershipExpiresOn is not { } expiresOn ||
             DateOnly.FromDateTime(DateTime.UtcNow) <= expiresOn));

    public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit,
        string? cursor, CancellationToken ct = default) =>
        ValueTask.FromResult(new Page<TenantMembershipView>([], null));
}

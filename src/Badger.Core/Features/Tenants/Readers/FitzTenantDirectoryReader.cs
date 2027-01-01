using Cntryl.Fitz;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Projections;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Tenants.Readers;

/// <summary>
///     Serves the "TenantDirectory" projector, which is <see cref="WorkloadScope.Global" /> on
///     <see cref="EventStreamPattern.ForPattern(string, string)" />("bdgrz", "tenants"), so its
///     realm is the fixed "bdgrz" rather than a tenant ID. Writes join its batch transaction, and
///     query-side reads open their own read-only transaction on that same realm.
/// </summary>
sealed class FitzTenantDirectoryReader(IKvClient client)
    : FitzKvProjectionStore(client, TenantDirectoryKeys.Route, "TenantDirectory"),
      ITenantDirectoryProjection,
      ITenantDirectoryReader
{
    const string Realm = "bdgrz";

    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        if (domainEvent is TenantRegistered registered)
        {
            await TenantDirectorySchema.Directory.InsertAsync(
                Transaction,
                new TenantView(registered.TenantId, registered.Name, registered.Slug,
                    Status: "provisioning",
                    LegalName: registered.LegalName ?? registered.Name,
                    OperatorUserId: registered.CreatorIsAdministrator ? null : registered.OwnerUserId,
                    RequiresInvitation: registered.FirstAdministratorEmail is not null &&
                                        !registered.CreatorIsAdministrator,
                    RequiresActivation: registered.ActivationRequired ||
                                        registered.FirstAdministratorEmail is not null),
                ct).ConfigureAwait(false);
        }
        else
        {
            if (domainEvent is TenantSlugChanged changed)
            {
                var old = await TenantDirectorySchema.Directory.GetAsync(Transaction, changed.TenantId, ct)
                    .ConfigureAwait(false);
                if (old is not null)
                    await TenantDirectorySchema.Directory.ReplaceAsync(Transaction, old,
                        old with { Slug = changed.NewSlug, Status = TenantDirectoryStatus.After(old, changed) ?? old.Status }, ct).ConfigureAwait(false);
                return;
            }
            var tenantId = domainEvent switch
            {
                TenantSlugConfirmed ev => ev.TenantId,
                TenantSlugRejected ev => ev.TenantId,
                TenantSuspended ev => ev.TenantId,
                TenantSuspendedV2 ev => ev.TenantId,
                TenantReactivated ev => ev.TenantId,
                TenantReactivatedV2 ev => ev.TenantId,
                TenantOffboardingStarted ev => ev.TenantId,
                TenantOffboardingStartedV2 ev => ev.TenantId,
                TenantActivated ev => ev.TenantId,
                TenantActivatedV2 ev => ev.TenantId,
                _ => Uuid.Empty,
            };
            if (tenantId != Uuid.Empty)
            {
                var current = await TenantDirectorySchema.Directory.GetAsync(Transaction, tenantId, ct)
                    .ConfigureAwait(false);
                if (current is not null)
                {
                    var status = TenantDirectoryStatus.After(current, domainEvent);
                    if (status is not null)
                        await TenantDirectorySchema.Directory.ReplaceAsync(
                            Transaction, current, current with { Status = status }, ct).ConfigureAwait(false);
                }
            }
        }
    }

    public async ValueTask<TenantView?> GetAsync(Uuid tenantId, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(Realm, ct).ConfigureAwait(false);
        return await TenantDirectorySchema.Directory.GetAsync(tx, tenantId, ct).ConfigureAwait(false);
    }

    public async ValueTask<Page<TenantView>> ListAsync(int limit, string? cursor,
        CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(Realm, ct).ConfigureAwait(false);
        return (await TenantDirectorySchema.Directory.QueryPrimaryAsync(tx, limit, cursor, ct)
            .ConfigureAwait(false)).ToPortiaPage();
    }
}

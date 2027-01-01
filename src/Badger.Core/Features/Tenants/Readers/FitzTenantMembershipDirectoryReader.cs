using Cntryl.Fitz;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Projections;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Tenants.Readers;

/// <summary>
///     Serves the "TenantMembership" projector: writes join its batch transaction, and query-side
///     reads open their own read-only transaction on the resource it writes for the given tenant.
/// </summary>
sealed class FitzTenantMembershipDirectoryReader
    : FitzKvProjectionStore,
      ITenantMembershipDirectoryProjection,
      ITenantMembershipDirectoryReader
{
    readonly IKvClient _client;
    readonly TimeProvider _clock;

    public FitzTenantMembershipDirectoryReader(IKvClient client, TimeProvider? clock = null)
        : base(client, TenantMembershipDirectoryKeys.Route, "TenantMembership")
    {
        _client = client;
        _clock = clock ?? TimeProvider.System;
    }

    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        if (domainEvent is MemberRegistered registered)
        {
            var current = await TenantMembershipDirectorySchema.Directory.GetAsync(Transaction,
                registered.UserId, ct).ConfigureAwait(false);
            if (current is null)
            {
                await TenantMembershipDirectorySchema.Directory.InsertAsync(Transaction,
                    new TenantMembershipView(registered.UserId, registered.TenantId,
                        registered.Affiliation, MembershipExpiresOn: registered.MembershipExpiresOn,
                        MembershipEpisodeId: registered.MembershipEpisodeId, ProgramIds: ProgramCap(registered)),
                    ct).ConfigureAwait(false);
            }
            else if (current.IsDeprovisioned)
            {
                await TenantMembershipDirectorySchema.Directory.ReplaceAsync(Transaction, current,
                    current with
                    {
                        Affiliation = registered.Affiliation,
                        MembershipExpiresOn = registered.MembershipExpiresOn,
                        MembershipEpisodeId = registered.MembershipEpisodeId,
                        ProgramIds = ProgramCap(registered),
                        PrimaryDesignationId = Uuid.Empty,
                        IsSuspended = false,
                        IsDeprovisioned = false,
                        SuspendedAt = null,
                        SuspendedByMemberId = Uuid.Empty,
                        SuspendedByDisplay = null,
                        SuspensionReason = null,
                        ReinstatedAt = null,
                        ReinstatedByMemberId = Uuid.Empty,
                        ReinstatedByDisplay = null,
                    }, ct).ConfigureAwait(false);
            }
            return;
        }

        switch (domainEvent)
        {
            case MemberMarkedPrimary marked:
                await ApplyPrimaryMarkAsync(marked.UserId, marked.TenantId, marked.MembershipEpisodeId,
                    marked.DesignationId, remove: false, ct).ConfigureAwait(false);
                break;
            case MemberPrimaryMarkRemoved removed:
                await ApplyPrimaryMarkAsync(removed.UserId, removed.TenantId, removed.MembershipEpisodeId,
                    removed.DesignationId, remove: true, ct).ConfigureAwait(false);
                break;
            case MemberSuspended suspended:
                var current = await TenantMembershipDirectorySchema.Directory.GetAsync(Transaction,
                    suspended.UserId, ct).ConfigureAwait(false);
                if (current is null)
                    throw new InvalidOperationException("A member suspension cannot project before registration.");
                await TenantMembershipDirectorySchema.Directory.ReplaceAsync(Transaction, current,
                    current with
                    {
                        IsSuspended = true,
                        SuspendedAt = suspended.SuspendedAt,
                        SuspendedByMemberId = suspended.SuspendedByMemberId,
                        SuspendedByDisplay = suspended.SuspendedByDisplay,
                        SuspensionReason = suspended.Reason,
                        ReinstatedAt = null,
                        ReinstatedByMemberId = Uuid.Empty,
                        ReinstatedByDisplay = null,
                    }, ct).ConfigureAwait(false);
                break;
            case MemberReinstated reinstated:
                var suspendedMembership = await TenantMembershipDirectorySchema.Directory.GetAsync(
                    Transaction, reinstated.UserId, ct).ConfigureAwait(false);
                if (suspendedMembership is null)
                    throw new InvalidOperationException("A member reinstatement cannot project before registration.");
                await TenantMembershipDirectorySchema.Directory.ReplaceAsync(Transaction, suspendedMembership,
                    suspendedMembership with
                    {
                        IsSuspended = false,
                        ReinstatedAt = reinstated.ReinstatedAt,
                        ReinstatedByMemberId = reinstated.ReinstatedByMemberId,
                        ReinstatedByDisplay = reinstated.ReinstatedByDisplay,
                    }, ct).ConfigureAwait(false);
                break;
            case MemberDeprovisioned deprovisioned:
                var active = await TenantMembershipDirectorySchema.Directory.GetAsync(Transaction,
                    deprovisioned.UserId, ct).ConfigureAwait(false);
                if (active is null)
                    throw new InvalidOperationException("A member deprovision cannot project before registration.");
                await TenantMembershipDirectorySchema.Directory.ReplaceAsync(Transaction, active,
                    active with
                    {
                        IsSuspended = false,
                        IsDeprovisioned = true,
                        DeprovisionedAt = deprovisioned.DeprovisionedAt,
                        DeprovisionedByMemberId = deprovisioned.DeprovisionedByMemberId,
                        DeprovisionedByDisplay = deprovisioned.DeprovisionedByDisplay,
                        DeprovisionReason = deprovisioned.Reason,
                    }, ct).ConfigureAwait(false);
                break;
        }
    }

    static Uuid[] ProgramCap(MemberRegistered registration) =>
        registration.ProgramIds?.Distinct().OrderBy(static id => id.ToString(), StringComparer.Ordinal).ToArray() ?? [];

    async ValueTask ApplyPrimaryMarkAsync(Uuid userId, Uuid tenantId, Uuid episodeId,
        Uuid designationId, bool remove, CancellationToken ct)
    {
        var current = await TenantMembershipDirectorySchema.Directory.GetAsync(Transaction, userId, ct)
            .ConfigureAwait(false);
        if (current is null)
            throw new InvalidOperationException("A primary mark cannot project before registration.");
        // A previous episode's outcome must not mark a re-invited member. A delayed release
        // must likewise leave a newer designation intact. These rows explain access; they do not grant it.
        if (current.TenantId != tenantId || current.MembershipEpisodeId != episodeId ||
            current.IsDeprovisioned || remove && current.PrimaryDesignationId != designationId)
            return;
        if (!remove && (current.IsSuspended || current.Affiliation == "guest" || designationId == Uuid.Empty ||
            current.PrimaryDesignationId != Uuid.Empty && current.PrimaryDesignationId != designationId))
            return;
        await TenantMembershipDirectorySchema.Directory.ReplaceAsync(Transaction, current,
            current with { PrimaryDesignationId = remove ? Uuid.Empty : designationId }, ct).ConfigureAwait(false);
    }

    public async ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId,
        CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId, ct).ConfigureAwait(false);
        return await TenantMembershipDirectorySchema.Directory.GetAsync(tx, userId, ct).ConfigureAwait(false);
    }

    public async ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
        await GetAsync(tenantId, userId, ct).ConfigureAwait(false) is { } membership &&
        membership.IsActiveOn(DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime));

    public async ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
        CancellationToken ct = default)
    {
        // Existing tenant directories predate the by_user index. Backfill from stable primary
        // records in bounded transactions before returning a list, so old memberships are visible
        // without resetting the projector checkpoint. Repeated backfills are idempotent.
        string route;
        await using (var routeTx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false))
            route = routeTx.Route;
        string? backfillCursor = null;
        do
        {
            var batch = await TenantMembershipDirectorySchema.Directory.BackfillAsync(
                _client, route, TenantMembershipDirectorySchema.ByUser,
                200, KvDurability.Sync, backfillCursor, ct).ConfigureAwait(false);
            backfillCursor = batch.NextCursor;
        } while (backfillCursor is not null);

        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        return (await TenantMembershipDirectorySchema.Directory.QueryAsync(tx,
            TenantMembershipDirectorySchema.ByUser.Query().Take(limit).After(cursor), ct).ConfigureAwait(false)).ToPortiaPage();
    }
}

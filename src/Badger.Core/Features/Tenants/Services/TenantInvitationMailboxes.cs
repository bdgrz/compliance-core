using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Tenants.Services;

/// <summary>
///     Handler-internal use of the mailbox claim owner. The invitation handler acquires the claim under its own
///     first-owner admission before it publishes the invitation, and the accepting handler releases exactly the
///     invitation and generation it accepted. An unknown acquire outcome recovers by hydrating the claim, which
///     names the holding invitation: a retry of the same invitation id finds its own claim and continues. No
///     separate reactor exists for the claim.
/// </summary>
public sealed class TenantInvitationMailboxes(IAggregateReader reader, IAggregateExecutor executor,
    ITenantInvitationDeliveryStore deliveries, TimeProvider clock)
{
    const int MaximumAttempts = 4;

    /// <summary>How long a claim whose invitation was never published blocks the mailbox.</summary>
    public static TimeSpan UnpublishedLease { get; } = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     Claims the mailbox for the invitation and returns the claim generation. A holder that can no longer be
    ///     accepted, or whose delivery definitely failed, is superseded; any other holder conflicts.
    /// </summary>
    public async ValueTask<Result<long>> AcquireAsync(IExecutionContext context, Uuid tenantId, string emailAddress,
        Uuid invitationId, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var claim = await reader.HydrateAsync(new TenantInvitationMailboxClaim(tenantId, emailAddress), ct)
                .ConfigureAwait(false);
            var superseded = Uuid.Empty;
            var supersededGeneration = 0L;
            if (claim.Holder != Uuid.Empty && claim.Holder != invitationId)
            {
                if (!await IsUnusableAsync(claim, tenantId, ct).ConfigureAwait(false))
                    return Result<long>.Failure(TenantInvitationMailboxClaim.PendingInvitationConflict);
                superseded = claim.Holder;
                supersededGeneration = claim.HolderGeneration;
            }

            try
            {
                return await executor.ExecuteAsync<TenantInvitationMailboxClaim, long>(
                    new TenantInvitationMailboxClaim(tenantId, emailAddress), mailbox =>
                    {
                        var claimed = mailbox.Claim(invitationId, clock.GetUtcNow(), superseded, supersededGeneration);
                        return claimed.IsSuccess ? AggregateOutcome.Commit(claimed) : AggregateOutcome.Discard(claimed);
                    }, context, ct).ConfigureAwait(false);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // A concurrent claim or release won the append; the next attempt decides against its result.
            }
        }
    }

    /// <summary>Releases the mailbox when the exact invitation and generation still hold it; anything else is a no-op.</summary>
    public async ValueTask<Result> ReleaseAsync(IExecutionContext context, Uuid tenantId, string emailAddress,
        Uuid invitationId, long generation, string reason, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await executor.ExecuteAsync(new TenantInvitationMailboxClaim(tenantId, emailAddress),
                    mailbox => AggregateOutcome.CommitOnSuccess(
                        mailbox.Release(invitationId, generation, reason, clock.GetUtcNow())), context, ct)
                    .ConfigureAwait(false);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // Another claim or release moved the mailbox; the next attempt compares the exact holder again.
            }
        }
    }

    async ValueTask<bool> IsUnusableAsync(TenantInvitationMailboxClaim claim, Uuid tenantId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var holder = await reader.HydrateAsync(new TenantInvitation(tenantId, claim.Holder), ct).ConfigureAwait(false);
        if (!holder.IsCreated)
            return now >= claim.ClaimedAt + UnpublishedLease;
        if (holder.IsAccepted || holder.IsAcceptanceRefused || holder.IsExpiredAt(now))
            return true;
        var delivery = await deliveries.ReadAsync(tenantId, claim.Holder, ct).ConfigureAwait(false);
        return delivery?.Status == TenantInvitationDeliveryRecord.Failed;
    }
}

using Cntryl.Fitz;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Projections;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Tenants.Readers;

sealed class FitzTenantInvitationDirectory(IKvClient client)
    : FitzKvProjectionStore(client, "kv://bdgrz/tenant-invitation-directory/projection",
        "TenantInvitationDirectory"),
      ITenantInvitationDirectoryReader, ITenantInvitationDirectoryProjection
{
    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        switch (domainEvent)
        {
            case TenantMemberInvited invited:
                var next = new TenantInvitationDirectoryEntry(invited.TenantId, invited.InvitationId,
                    invited.EmailAddress, invited.Affiliation, invited.Administrator, invited.BuiltInRole,
                    invited.ExpiresAt, invited.InvitedBy, null, invited.GuestProgramIdsManifest, invited.GuestExpiresOn);
                var prior = await TenantInvitationDirectorySchema.Directory.GetAsync(Transaction,
                    invited.EmailAddress, ct).ConfigureAwait(false);
                if (prior is null)
                    await TenantInvitationDirectorySchema.Directory.InsertAsync(Transaction,
                        next, ct).ConfigureAwait(false);
                else
                    await TenantInvitationDirectorySchema.Directory.ReplaceAsync(Transaction,
                        prior, next, ct).ConfigureAwait(false);
                break;
            case TenantInvitationAccepted accepted:
                var current = await TenantInvitationDirectorySchema.Directory.GetAsync(Transaction,
                    accepted.EmailAddress, ct).ConfigureAwait(false);
                if (current is null || current.TenantId != accepted.TenantId)
                    throw new InvalidOperationException(
                        "An invitation cannot be accepted before it is projected.");
                // A later invitation of the same mailbox already replaced this one; its acceptance is history.
                if (current.InvitationId == accepted.InvitationId)
                    await TenantInvitationDirectorySchema.Directory.ReplaceAsync(Transaction,
                        current, current with { AcceptedUserId = accepted.UserId }, ct)
                        .ConfigureAwait(false);
                break;
            case TenantInvitationAcceptanceRefused refused:
                var invitation = await TenantInvitationDirectorySchema.Directory.GetAsync(Transaction,
                    refused.EmailAddress, ct).ConfigureAwait(false);
                if (invitation is null || invitation.TenantId != refused.TenantId)
                    throw new InvalidOperationException("An invitation acceptance refusal cannot precede its invitation.");
                if (invitation.InvitationId == refused.InvitationId)
                    await TenantInvitationDirectorySchema.Directory.ReplaceAsync(Transaction, invitation,
                        invitation with { AcceptanceRefused = true }, ct).ConfigureAwait(false);
                break;
        }
    }

    public async ValueTask<TenantInvitationDirectoryEntry?> GetAsync(Uuid tenantId,
        string emailAddress, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        return await TenantInvitationDirectorySchema.Directory.GetAsync(tx, emailAddress, ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<Page<TenantInvitationDirectoryEntry>> ListAsync(Uuid tenantId,
        int limit, string? cursor, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        return (await TenantInvitationDirectorySchema.Directory.QueryAsync(tx,
            TenantInvitationDirectorySchema.ByEmail.Query().Take(Math.Clamp(limit, 1, 200))
                .After(cursor), ct).ConfigureAwait(false)).ToPortiaPage();
    }
}

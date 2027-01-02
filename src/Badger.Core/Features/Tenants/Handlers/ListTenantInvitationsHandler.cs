using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Readers;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Tenants.Handlers;

public sealed class ListTenantInvitationsHandler(ITenantInvitationDirectoryReader directory,
    ITenantMembershipDirectoryReader memberships, ITenantInvitationDeliveryStore deliveries,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<ListTenantInvitations, Page<TenantInvitationView>>
{
    public async ValueTask<Result<Page<TenantInvitationView>>> HandleAsync(
        IRequestContext<ListTenantInvitations> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Failure(RequestErrorKind.Validation,
                "The tenant invitation list limit must be between 1 and 200.");
        if (request.EmailAddress is not null && request.Cursor is not null)
            return Failure(RequestErrorKind.Validation,
                "The tenant invitation cursor cannot be used with an email address filter.");
        var now = clock.GetUtcNow();
        if (request.EmailAddress is not null)
        {
            if (!EmailAddresses.TryNormalize(request.EmailAddress, out var normalized))
                return Failure(RequestErrorKind.Validation, "Enter a valid email address.");
            var invitation = await directory.GetAsync(request.TenantId, normalized, ct)
                .ConfigureAwait(false);
            if (invitation is null)
                return Result<Page<TenantInvitationView>>.Success(new Page<TenantInvitationView>([], null));
            if (invitation.TenantId != request.TenantId)
                return Failure(RequestErrorKind.NotFound, "The tenant invitations were not found.");
            var view = await ToViewAsync(invitation, now, ct).ConfigureAwait(false);
            return Result<Page<TenantInvitationView>>.Success(new Page<TenantInvitationView>([view], null));
        }

        Page<TenantInvitationDirectoryEntry> page;
        try
        {
            page = await directory.ListAsync(request.TenantId, request.Limit ?? 50,
                request.Cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Failure(RequestErrorKind.Validation, "The tenant invitation cursor is invalid.");
        }
        if (page.Items.Any(invitation => invitation.TenantId != request.TenantId))
            return Failure(RequestErrorKind.NotFound, "The tenant invitations were not found.");
        var views = new List<TenantInvitationView>(page.Items.Length);
        foreach (var entry in page.Items)
            views.Add(await ToViewAsync(entry, now, ct).ConfigureAwait(false));
        return Result<Page<TenantInvitationView>>.Success(new Page<TenantInvitationView>([.. views], page.NextCursor));
    }

    async ValueTask<TenantInvitationView> ToViewAsync(TenantInvitationDirectoryEntry entry,
        DateTimeOffset now, CancellationToken ct)
    {
        var status = entry.AcceptanceRefused ? "refused" : now >= entry.ExpiresAt ? "expired" : "pending";
        if (!entry.AcceptanceRefused && entry.AcceptedUserId is { } userId)
        {
            status = "accepted_pending_activation";
            // Invitation activation is complete once registration projects. Suspension
            // revokes access but does not undo that accepted registration.
            var member = await memberships.GetAsync(entry.TenantId.ToString(), userId, ct)
                .ConfigureAwait(false);
            if (member is not null && member.TenantId == entry.TenantId &&
                member.UserId == userId)
                status = "active";
        }
        if (!entry.AcceptanceRefused && entry.GuestExpiresOn is { } guestExpiresOn &&
            DateOnly.FromDateTime(now.UtcDateTime) > guestExpiresOn)
            status = "expired";
        var delivery = await deliveries.ReadAsync(entry.TenantId, entry.InvitationId, ct).ConfigureAwait(false);
        IReadOnlyList<Uuid>? programIds = null;
        if (entry.GuestProgramIdsManifest is { } manifest)
            programIds = (await content.ReadJsonAsync<IReadOnlyList<Uuid>>(entry.TenantId.ToString(), manifest, ct)
                .ConfigureAwait(false)).ToArray();
        return new TenantInvitationView(entry.TenantId, entry.EmailAddress,
            entry.Affiliation, entry.Administrator, entry.BuiltInRole, status,
            entry.ExpiresAt, entry.InvitedBy, entry.AcceptedUserId,
            programIds, entry.GuestExpiresOn)
        {
            InvitationId = entry.InvitationId,
            DeliveryStatus = delivery?.Status ?? TenantInvitationDeliveryRecord.Pending,
        };
    }

    static Result<Page<TenantInvitationView>> Failure(RequestErrorKind kind, string message) =>
        Result<Page<TenantInvitationView>>.Failure(new RequestError(kind, message));
}

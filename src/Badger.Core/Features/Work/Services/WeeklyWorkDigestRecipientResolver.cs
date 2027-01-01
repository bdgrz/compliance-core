using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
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
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Aggregates;
namespace Badger.Features.Work.Services;

/// <summary>Checks current member, opt-out, and verified-address source records before delivery.</summary>
public sealed class WeeklyWorkDigestRecipientResolver(IAggregateReader reader,
    IEmailAddressDirectoryReader emailAddresses)
{
    public async ValueTask<string?> SuppressionReasonAsync(Uuid tenantId, Uuid memberId,
        CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || memberId == Uuid.Empty)
            return "member_inactive";

        var member = await reader.HydrateAsync(Member.ForVerification(tenantId, memberId), ct)
            .ConfigureAwait(false);
        if (!member.IsRegistered || member.IsSuspended || member.IsDeprovisioned ||
            member.UserId == Uuid.Empty || RbacIds.Member(tenantId, member.UserId) != memberId)
            return "member_inactive";
        if (member.Affiliation == "guest")
            return "guest_member";

        var preference = await reader.HydrateAsync(new WorkDigestPreference(tenantId, memberId), ct)
            .ConfigureAwait(false);
        if (!preference.Read().EmailDigestEnabled)
            return "email_digest_opted_out";

        return await HasVerifiedAddressAsync(member.UserId, ct).ConfigureAwait(false)
            ? null
            : "verified_email_unavailable";
    }

    async ValueTask<bool> HasVerifiedAddressAsync(Uuid userId, CancellationToken ct)
    {
        string? cursor = null;
        do
        {
            var page = await emailAddresses.ListAsync(userId, 50, cursor, ct).ConfigureAwait(false);
            foreach (var addressView in page.Items)
            {
                if (addressView.UserId != userId || string.IsNullOrWhiteSpace(addressView.EmailAddress))
                    continue;
                var address = await reader.HydrateAsync(new EmailAddress(addressView.EmailAddress), ct)
                    .ConfigureAwait(false);
                if (address.Owner == userId && address.IsVerified)
                    return true;
            }
            cursor = page.NextCursor;
        } while (cursor is not null);
        return false;
    }
}

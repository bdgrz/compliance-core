using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Controls.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Events;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Tenants.Models;

/// <summary>
///     The one immutable effect payload of an invitation's delivery process: the exact recipient and the digest and
///     key that identify the exact token to send. The bearer token itself is derived from the protected key when it
///     is sent and never stored.
/// </summary>
public sealed record TenantInvitationDeliveryPayload(Uuid TenantId, Uuid InvitationId, string EmailAddress,
    string TokenHash, string? TokenKeyId, DateTimeOffset ExpiresAt)
{
    /// <summary>Schema of the frozen payload content.</summary>
    public const string Schema = "tenant-invitation-delivery-payload.v1";

    /// <summary>The payload the invitation fact freezes.</summary>
    public static TenantInvitationDeliveryPayload Of(TenantMemberInvited invited) =>
        new(invited.TenantId, invited.InvitationId, invited.EmailAddress, invited.TokenHash, invited.TokenKeyId,
            invited.ExpiresAt);
}

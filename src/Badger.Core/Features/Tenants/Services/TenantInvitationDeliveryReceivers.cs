using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Commands;
namespace Badger.Features.Tenants.Services;

/// <summary>The receiver names of the invitation delivery process, as the process catalog spells them.</summary>
public static class TenantInvitationDeliveryReceivers
{
    public const string SendTenantInvitation = nameof(SendTenantInvitation);
    public const string RecordTenantInvitationDeliverySent = nameof(RecordTenantInvitationDeliverySent);
    public const string RecordTenantInvitationDeliveryFailed = nameof(RecordTenantInvitationDeliveryFailed);
    public const string RecordTenantInvitationDeliveryUnknown = nameof(RecordTenantInvitationDeliveryUnknown);
}

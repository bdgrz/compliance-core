using Cntryl.Portia;
using Badger.Features.FirmServices.Models;
namespace Badger.Features.FirmServices.Events;

/// <summary>One immutable grant or revocation of a partner duty.</summary>
[Discriminator("bdgrz.firm-services.partner.designated", 1)]
public sealed record PartnerDesignated(Uuid UserId, string Duty, long Revision, string Reason,
    FirmServiceReceipt Receipt) : DomainEvent;

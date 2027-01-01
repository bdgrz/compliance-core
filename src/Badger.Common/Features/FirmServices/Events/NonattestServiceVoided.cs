using Cntryl.Portia;
using Badger.Features.FirmServices.Models;
namespace Badger.Features.FirmServices.Events;

/// <summary>Retained per-record advisory service fact.</summary>
[Discriminator("bdgrz.firm-services.nonattest.voided", 1)]
public sealed record NonattestServiceVoided(Uuid TenantId, Uuid RecordId, long Revision,
    string Reason, FirmServiceReceipt Receipt) : DomainEvent;

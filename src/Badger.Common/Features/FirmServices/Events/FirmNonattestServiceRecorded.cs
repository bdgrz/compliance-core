using Cntryl.Portia;
using Badger.Features.FirmServices.Models;
namespace Badger.Features.FirmServices.Events;

/// <summary>Retained per-record advisory service fact.</summary>
[Discriminator("bdgrz.firm-services.nonattest.recorded", 1)]
public sealed record FirmNonattestServiceRecorded(Uuid TenantId, Uuid RecordId, long Revision,
    NonattestServiceTerms Terms, FirmServiceReceipt Receipt) : DomainEvent;

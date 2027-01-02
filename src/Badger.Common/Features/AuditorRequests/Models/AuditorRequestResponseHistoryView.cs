using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>
///     The complete response draft, review, delivery, and disposition history for a request.
///     <paramref name="SupersedesResponseId" /> is the earlier response this one answers in place of, and
///     <paramref name="Discard" /> is present once an undelivered response was discarded.
/// </summary>
public sealed record AuditorRequestResponseHistoryView(
    Uuid ResponseId,
    int CurrentVersion,
    int? DeliveredVersion,
    string Status,
    IReadOnlyList<AuditorResponseVersionView> Versions,
    AuditorResponseDeliveryView? Delivery,
    AuditorResponseDispositionView? Disposition,
    Uuid? SupersedesResponseId = null,
    AuditorResponseDiscardView? Discard = null);

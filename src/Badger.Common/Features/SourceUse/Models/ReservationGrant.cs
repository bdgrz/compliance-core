using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.SourceUse.Models;

/// <summary>
///     The token a receiver issues for one granted use. <paramref name="ReservationGeneration" /> is the receiver's own
///     monotonic counter, distinct from the source generation and from any content revision. An exact retry returns the
///     original grant.
/// </summary>
public sealed record ReservationGrant(ReservationKey Key, ulong ReservationGeneration, NativeFactReference GrantEvent);

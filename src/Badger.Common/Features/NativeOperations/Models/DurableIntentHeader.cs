using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.NativeOperations.Models;

/// <summary>Values frozen at first native admission; child effects copy this header unchanged.</summary>
public sealed record DurableIntentHeader(Uuid RootOperationId, EventStreamAddress FirstOwner,
    EventStreamAddress AffectedOwner, EventStreamAddress ExpectedRevisionOwner, ActorReference OriginalActor,
    string Episode, ulong? OriginalExpectedRevision, string AuthoredIntentSha256, DateTimeOffset AcceptedAt);

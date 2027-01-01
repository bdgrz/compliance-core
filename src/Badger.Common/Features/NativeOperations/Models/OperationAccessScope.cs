using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.NativeOperations.Models;

/// <summary>Server-created closed access scope keyed by canonical command kind.</summary>
public sealed record OperationAccessScope(string Realm, string PolicyKey, ActorReference OriginalActor,
    Uuid? TenantId, Uuid? ProgramId, EventStreamAddress AffectedOwner, ImmutableContentRef? TypedVisibilitySelector);

using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Commands;
namespace Badger.Features.TechnologyInventory.Commands;

/// <summary>
///     Trusted process command that atomically cancels the exact pending location change and fences its local delayed apply.
///     An already applied change recovers forward instead.
/// </summary>
[Discriminator("bdgrz.location.cancel-location-change", 1)]
public sealed record CancelLocationChange(Uuid CommandId, Uuid TenantId, Uuid RecordId, Uuid ChangeOperationId,
    long ExpectedRevision, ImmutableContentRef DefiniteFailureProof) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

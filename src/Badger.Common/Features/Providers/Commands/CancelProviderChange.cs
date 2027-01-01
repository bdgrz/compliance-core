using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.TechnologyInventory.Commands;
namespace Badger.Features.Providers.Commands;

/// <summary>
///     Trusted process command that atomically cancels the exact pending provider change and fences its local delayed apply.
///     An already applied change recovers forward instead.
/// </summary>
[Discriminator("bdgrz.provider.cancel-provider-change", 1)]
public sealed record CancelProviderChange(Uuid CommandId, Uuid TenantId, Uuid RecordId, Uuid ChangeOperationId,
    long ExpectedRevision, ImmutableContentRef DefiniteFailureProof) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

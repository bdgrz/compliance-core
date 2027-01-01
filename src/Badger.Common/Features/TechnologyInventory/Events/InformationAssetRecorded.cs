using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Proofs.Models;
using Cntryl.Portia;

namespace Badger.Features.TechnologyInventory.Events;

[Discriminator("bdgrz.inventory.information_asset.recorded", 1)]
public sealed record InformationAssetRecorded(Uuid TenantId, Uuid InformationAssetId, long Revision,
    InformationAssetContent Content, ActorReference Actor, DateTimeOffset ChangedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse) : DomainEvent, IInformationAssetFact;

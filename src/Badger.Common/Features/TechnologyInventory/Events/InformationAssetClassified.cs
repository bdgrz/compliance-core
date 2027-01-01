using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Proofs.Models;
using Cntryl.Portia;

namespace Badger.Features.TechnologyInventory.Events;

[Discriminator("bdgrz.inventory.information_asset.classified", 1)]
public sealed record InformationAssetClassified(Uuid TenantId, Uuid InformationAssetId, long Revision,
    InformationAssetContent Content, string PreviousClassification, string Classification, ActorReference Actor, DateTimeOffset ChangedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse) : DomainEvent, IInformationAssetFact;

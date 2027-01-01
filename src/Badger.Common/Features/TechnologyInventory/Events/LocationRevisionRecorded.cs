using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Events;

/// <summary>
///     Applies one complete, attributed location change after its active name was claimed; revision 1 creates it.
///     The complete normalized <see cref="LocationContent" /> is the content behind <paramref name="ContentContent" />.
/// </summary>
[Discriminator("bdgrz.inventory.location.revision_recorded", 1)]
public sealed record LocationRevisionRecorded(Uuid TenantId, Uuid LocationId, long Revision,
    ImmutableContentRef ContentContent, ActorReference Actor, DateTimeOffset ChangedAt,
    OperationProvenance Operation, ImmutableContentRef Intent, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INamedRecordAppliedFact
{
    /// <summary>Schema of the content behind <see cref="ContentContent" />.</summary>
    public const string ContentSchema = "LocationRevisionRecorded.ContentContent.v1";

    Uuid INamedRecordAppliedFact.RecordTenantId => TenantId;

    Uuid INamedRecordAppliedFact.RecordId => LocationId;

    long INamedRecordAppliedFact.RecordRevision => Revision;
}

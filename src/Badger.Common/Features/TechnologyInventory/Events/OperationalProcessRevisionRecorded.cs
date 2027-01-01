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
///     Applies one complete, attributed operational process change after its active name was claimed; revision 1
///     creates it. The complete normalized <see cref="OperationalProcessContent" /> is the content behind
///     <paramref name="ContentContent" />.
/// </summary>
[Discriminator("bdgrz.inventory.operational_process.revision_recorded", 1)]
public sealed record OperationalProcessRevisionRecorded(Uuid TenantId, Uuid OperationalProcessId, long Revision,
    ImmutableContentRef ContentContent, ActorReference Actor, DateTimeOffset ChangedAt,
    OperationProvenance Operation, ImmutableContentRef Intent, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INamedRecordAppliedFact
{
    /// <summary>Schema of the content behind <see cref="ContentContent" />.</summary>
    public const string ContentSchema = "OperationalProcessRevisionRecorded.ContentContent.v1";

    Uuid INamedRecordAppliedFact.RecordTenantId => TenantId;

    Uuid INamedRecordAppliedFact.RecordId => OperationalProcessId;

    long INamedRecordAppliedFact.RecordRevision => Revision;
}

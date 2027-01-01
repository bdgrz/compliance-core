using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Events;

/// <summary>Records the ArtifactDisclosureDelivered domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.retention.artifact-disclosure-delivered", 1)]
public sealed record ArtifactDisclosureDelivered(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    ArtifactDisclosureView State,
    DateTimeOffset OccurredAt) : DomainEvent;

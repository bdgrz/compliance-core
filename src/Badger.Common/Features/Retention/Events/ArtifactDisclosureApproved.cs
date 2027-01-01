using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Events;

/// <summary>Records the ArtifactDisclosureApproved domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.retention.artifact-disclosure-approved", 1)]
public sealed record ArtifactDisclosureApproved(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    ArtifactDisclosureView State,
    DateTimeOffset OccurredAt) : DomainEvent;

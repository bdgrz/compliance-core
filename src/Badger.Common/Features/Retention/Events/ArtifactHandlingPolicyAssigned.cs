using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Events;

/// <summary>Records the ArtifactHandlingPolicyAssigned domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.retention.artifact-handling-policy-assigned", 1)]
public sealed record ArtifactHandlingPolicyAssigned(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    EvidenceHandlingPolicyView State,
    DateTimeOffset OccurredAt) : DomainEvent;

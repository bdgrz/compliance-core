using Cntryl.Portia;
using Badger.Features.Retention.Models;

namespace Badger.Features.Retention.Events;

/// <summary>The artifact owner refused to release its content to this disclosure, which ends it undelivered.</summary>
[Discriminator("bdgrz.retention.artifact-disclosure-refused", 1)]
public sealed record ArtifactDisclosureRefused(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ArtifactDisclosureView State, DateTimeOffset OccurredAt, string Reason) : DomainEvent;

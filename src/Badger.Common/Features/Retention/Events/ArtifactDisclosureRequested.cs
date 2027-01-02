using Cntryl.Portia;
using Badger.Features.Retention.Models;

namespace Badger.Features.Retention.Events;

/// <summary>A member approved one disclosure at the artifact revision they saw; the artifact owner still has to release it.</summary>
[Discriminator("bdgrz.retention.artifact-disclosure-requested", 1)]
public sealed record ArtifactDisclosureRequested(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ArtifactDisclosureView State, DateTimeOffset OccurredAt, long ArtifactRevision) : DomainEvent;

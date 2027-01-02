using Cntryl.Portia;

namespace Badger.Features.Evidence.Events;

/// <summary>The artifact owner released its content to one requested disclosure at the revision its approver saw.</summary>
[Discriminator("bdgrz.evidence.artifact.disclosure-released", 1)]
public sealed record EvidenceArtifactDisclosureReleased(Uuid TenantId, Uuid ArtifactId, long Revision,
    Uuid DisclosureId, long ArtifactRevision, string HandlingClass, DateTimeOffset ReleasedAt) : DomainEvent;

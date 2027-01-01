using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.Evidence.Events;

/// <summary>Records an attributed decision that a malware quarantine was a false positive.</summary>
[Discriminator("bdgrz.evidence.artifact.quarantine_released", 1)]
public sealed record EvidenceArtifactQuarantineReleased(Uuid TenantId, Uuid ArtifactId,
    long Revision, Uuid RequestId, string RescanState, DateTimeOffset RescannedAt,
    string Rationale, ActorReference DecidedBy, DateTimeOffset DecidedAt) : DomainEvent;

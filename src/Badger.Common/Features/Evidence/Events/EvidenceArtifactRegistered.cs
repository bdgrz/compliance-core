using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Events;

/// <summary>Registers uploaded content as evidence awaiting inspection; the content is not yet available.</summary>
[Discriminator("bdgrz.evidence.artifact.registered", 1)]
public sealed record EvidenceArtifactRegistered(Uuid TenantId, Uuid ArtifactId,
    EvidenceArtifactContent Content, string ContentSha256, long ContentLength,
    ActorReference Collector, DateTimeOffset RegisteredAt) : DomainEvent;

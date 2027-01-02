using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Events;

/// <summary>One member's download of one artifact. The revision is the artifact's own when the download was issued.</summary>
[Discriminator("bdgrz.evidence.evidence-artifact-download-issued", 1)]
public sealed record EvidenceArtifactDownloadIssued(
    Uuid TenantId,
    Uuid ArtifactId,
    long Revision,
    Uuid RequestId,
    string ContentSha256,
    long ContentLength,
    string Purpose,
    ActorReference IssuedBy,
    DateTimeOffset IssuedAt) : DomainEvent;

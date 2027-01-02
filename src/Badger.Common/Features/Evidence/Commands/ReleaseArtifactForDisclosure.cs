using Cntryl.Portia;
using Badger.Features.Evidence.Models;

namespace Badger.Features.Evidence.Commands;

/// <summary>Internal reaction: asks the artifact owner to release its content to one requested disclosure.</summary>
[Discriminator("bdgrz.evidence.artifact.disclosure.release", 1)]
public sealed record ReleaseArtifactForDisclosure(Uuid TenantId, Uuid ArtifactId, Uuid DisclosureId,
    long ArtifactRevision) : IRequest<ArtifactDisclosureRelease>;

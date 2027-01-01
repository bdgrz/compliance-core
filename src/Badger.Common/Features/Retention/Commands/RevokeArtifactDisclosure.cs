using Cntryl.Portia;
using Badger.Features.Retention.Contracts;
namespace Badger.Features.Retention.Commands;

/// <summary>Records the revoke artifact disclosure intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.retention.revoke-artifact-disclosure", 1)]
public sealed record RevokeArtifactDisclosure(Uuid TenantId, Uuid DisclosureId, Uuid ArtifactId,
    long ExpectedRevision, string Rationale) : IRequest, IArtifactDisclosureRequest, ICallable;

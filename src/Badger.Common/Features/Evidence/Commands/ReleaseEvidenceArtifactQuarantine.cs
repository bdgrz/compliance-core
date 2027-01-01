using Cntryl.Portia;
using Badger.Features.Retention.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.Evidence.Commands;

/// <summary>Releases a malware-quarantined artifact after a clean rescan and an attributed admin decision.</summary>
[Discriminator("bdgrz.evidence.artifact.quarantine.release", 1)]
public sealed record ReleaseEvidenceArtifactQuarantine(Uuid TenantId, Uuid ArtifactId,
    long ExpectedRevision, string Rationale) : IRequest, IArtifactRetentionAdminRequest,
    IClientManagementMutationRequest, ICallable;

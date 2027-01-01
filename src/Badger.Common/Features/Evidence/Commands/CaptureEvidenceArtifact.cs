using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Commands;

/// <summary>Uploads and registers one evidence artifact for governed inspection and storage.</summary>
[Discriminator("bdgrz.evidence.artifact.capture", 1)]
public sealed record CaptureEvidenceArtifact(Uuid TenantId, byte[] Content, EvidenceArtifactContent Metadata)
    : IRequest<EvidenceCapture>, IClientManagementMutationRequest, ICallable;

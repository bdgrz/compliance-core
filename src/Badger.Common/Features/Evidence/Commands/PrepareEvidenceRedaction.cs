using Cntryl.Portia;
using Badger.Features.Evidence.Contracts;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Evidence.Commands;

[Discriminator("bdgrz.evidence.redaction.prepare", 2)]
public sealed record PrepareEvidenceRedaction(Uuid CommandId, Uuid TenantId, Uuid RedactionId, long ExpectedRevision,
    Uuid OriginalArtifactId, Uuid DerivedArtifactId, string Provenance, string Reason)
    : IRequest<EvidenceRedactionView>, IEvidenceRedactionMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

using Cntryl.Portia;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Evidence.Queries;

[Discriminator("bdgrz.evidence.redaction.get", 1)]
public sealed record GetEvidenceRedaction(Uuid TenantId, Uuid RedactionId)
    : IReadOnlyRequest, IRequest<EvidenceRedactionView>, ICallable;

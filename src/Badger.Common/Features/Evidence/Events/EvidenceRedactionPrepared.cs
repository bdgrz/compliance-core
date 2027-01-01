using Cntryl.Portia;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Evidence.Events;

[Discriminator("bdgrz.evidence.redaction.prepared", 1)]
public sealed record EvidenceRedactionPrepared(Uuid TenantId, Uuid RedactionId,
    long ExpectedRevision, EvidenceRedactionPreparationFact Preparation) : DomainEvent;

using Cntryl.Portia;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Evidence.Events;

[Discriminator("bdgrz.evidence.redaction.approved", 1)]
public sealed record EvidenceRedactionApproved(Uuid TenantId, Uuid RedactionId,
    long ExpectedRevision, EvidenceRedactionApprovalFact Approval) : DomainEvent;

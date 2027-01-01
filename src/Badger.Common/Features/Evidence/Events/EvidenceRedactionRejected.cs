using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;

namespace Badger.Features.Evidence.Events;

[Discriminator("bdgrz.evidence.redaction.rejected", 1)]
public sealed record EvidenceRedactionRejected(Uuid TenantId, Uuid RedactionId, long ExpectedRevision,
    EvidenceRedactionRejectionFact Rejection, OperationProvenance Operation, ImmutableContentRef SourceProofs,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

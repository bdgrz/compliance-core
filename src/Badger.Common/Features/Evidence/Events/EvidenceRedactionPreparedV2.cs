using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Evidence.Events;

/// <summary>Native preparation with exact source qualification and frozen original result; occupied inline v1 remains legacy.</summary>
[Discriminator("bdgrz.evidence.redaction.prepared", 2)]
public sealed record EvidenceRedactionPreparedV2(Uuid TenantId, Uuid RedactionId, long ExpectedRevision,
    EvidenceRedactionPreparationFact Preparation, OperationProvenance Operation, ImmutableContentRef SourceProofs,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

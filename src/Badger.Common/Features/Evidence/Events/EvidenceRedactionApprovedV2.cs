using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Evidence.Events;

/// <summary>Native personal approval of an exact preparation and observed available derivative.</summary>
[Discriminator("bdgrz.evidence.redaction.approved", 2)]
public sealed record EvidenceRedactionApprovedV2(Uuid TenantId, Uuid RedactionId, long ExpectedRevision,
    EvidenceRedactionApprovalFact Approval, OperationProvenance Operation, ImmutableContentRef SourceProofs,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

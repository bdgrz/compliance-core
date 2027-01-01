using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>
///     The completion of one corrective action on its own owner. <paramref name="EvidenceManifest" /> is the complete
///     evidence list as verified immutable content, with every item and its order preserved.
/// </summary>
[Discriminator("bdgrz.finding.corrective_action.completed", 3)]
public sealed record CorrectiveActionCompletedV2(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long Revision, Uuid ActionId, string ResolutionNotes, ImmutableContentRef EvidenceManifest,
    Uuid CompletedByMemberId, ActorReference CompletedBy, DateTimeOffset CompletedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

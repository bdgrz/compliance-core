using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Operations.Events;

/// <summary>
///     The independent review decision on one exact attestation version. The complete
///     <see cref="ControlOccurrenceReviewView" /> is verified immutable content.
/// </summary>
[Discriminator("bdgrz.control.occurrence.reviewed", 2)]
public sealed record ControlOccurrenceReviewed(Uuid TenantId, Uuid ProgramId, Uuid ControlId, Uuid OccurrenceId,
    long Revision, ImmutableContentRef ReviewContent, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult,
    string Outcome = "approved") : DomainEvent, INativeOperationFact;

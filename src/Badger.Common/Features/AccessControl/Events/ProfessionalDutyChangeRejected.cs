using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A pending professional-duty change was rejected before any designation changed. The rejection fences the
///     assertion claim and the apply step against late delivery.
/// </summary>
[Discriminator("bdgrz.firm-professional-duty-designation.professional-duty-change-rejected", 1)]
public sealed record ProfessionalDutyChangeRejected(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The root native acceptance of a professional-duty change. The designation changes only when the process claims
///     the signed assertion and <see cref="FirmProfessionalDutyDesignationRecorded" /> or
///     <see cref="FirmProfessionalDutyDesignationRevoked" /> follows.
/// </summary>
[Discriminator("bdgrz.firm-professional-duty-designation.professional-duty-change-accepted", 1)]
public sealed record ProfessionalDutyChangeAccepted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

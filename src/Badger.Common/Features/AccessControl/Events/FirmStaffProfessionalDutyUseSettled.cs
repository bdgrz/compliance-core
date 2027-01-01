using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The staff use for one professional-duty change ended, after the recorded designation or after the rejection
///     fence. A settlement before any grant fences the key against late acquisition.
/// </summary>
[Discriminator("bdgrz.firm-staff-record.firm-staff-professional-duty-use-settled", 1)]
public sealed record FirmStaffProfessionalDutyUseSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, ISourceUseFact;

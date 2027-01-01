using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.Exports.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A signed active assertion recorded or refreshed the designation. The complete
///     <see cref="FirmProfessionalDutyDesignationView" /> is immutable content; no cumulative catalog is carried.
/// </summary>
[Discriminator("bdgrz.firm.professional-duty.designation-recorded", 1)]
public sealed record FirmProfessionalDutyDesignationRecorded(Uuid OperationId, ImmutableContentRef DesignationContent,
    string SignedAssertion, OperationProvenance Operation, ulong Revision, ImmutableContentRef Intent,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

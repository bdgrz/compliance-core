using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>A pending registration was rejected because another staff record owns the canonical user.</summary>
[Discriminator("bdgrz.firm-staff-record.firm-staff-registration-rejected", 1)]
public sealed record FirmStaffRegistrationRejected(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

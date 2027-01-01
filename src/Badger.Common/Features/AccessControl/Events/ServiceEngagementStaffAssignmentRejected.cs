using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A requested positive staff assignment was rejected before the irreversible authorization. The rejection fences
///     the pending assignment against late delivery; the engagement and every earlier permanent wall are retained.
/// </summary>
[Discriminator("bdgrz.service-engagement-independence.service-engagement-staff-assignment-rejected", 1)]
public sealed record ServiceEngagementStaffAssignmentRejected(EventStreamAddress Owner, long Revision,
    long Generation, ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

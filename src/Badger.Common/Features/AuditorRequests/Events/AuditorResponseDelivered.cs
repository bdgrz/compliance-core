using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     The exact version of a response was intentionally delivered. <paramref name="Change" /> is the
///     <see cref="AuditorResponseDeliveryView" />; the delivery is immutable.
/// </summary>
[Discriminator("bdgrz.auditorrequests.auditor-response-delivered", 1)]
public sealed record AuditorResponseDelivered(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation, long Version,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

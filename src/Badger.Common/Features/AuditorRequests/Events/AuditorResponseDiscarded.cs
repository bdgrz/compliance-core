using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     An undelivered response was discarded; no later fact changes it. <paramref name="Change" /> is the
///     <c>AuditorResponseDiscardView</c>.
/// </summary>
[Discriminator("bdgrz.auditorrequests.auditor-response-discarded", 1)]
public sealed record AuditorResponseDiscarded(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

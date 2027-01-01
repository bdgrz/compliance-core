using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     A resolved request was reopened as the root native fact of its operation. The request generation advances and
///     <paramref name="Change" /> is the <c>AuditorRequestReopenContent</c>.
/// </summary>
[Discriminator("bdgrz.auditorrequests.auditor-request-reopened", 1)]
public sealed record AuditorRequestReopened(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

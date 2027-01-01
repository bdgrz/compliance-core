using Cntryl.Portia;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     The independent disclosure review of the exact submitted version. <paramref name="Change" /> is the
///     <see cref="AuditorResponseReviewView" />; <paramref name="Outcome" /> is approved or rejected.
/// </summary>
[Discriminator("bdgrz.auditorrequests.auditor-response-disclosure-reviewed", 1)]
public sealed record AuditorResponseDisclosureReviewed(Uuid TenantId, Uuid SubjectId, long Revision,
    Uuid? ActorMemberId, ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    long Version, string Outcome, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

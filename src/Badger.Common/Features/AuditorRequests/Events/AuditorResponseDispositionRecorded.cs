using Cntryl.Portia;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     The external disposition of the exact delivered version. <paramref name="Change" /> is the
///     <see cref="AuditorResponseDispositionView" />; the disposition is immutable.
/// </summary>
[Discriminator("bdgrz.auditorrequests.auditor-response-disposition-recorded", 1)]
public sealed record AuditorResponseDispositionRecorded(Uuid TenantId, Uuid SubjectId, long Revision,
    Uuid? ActorMemberId, ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    long Version, string Outcome, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

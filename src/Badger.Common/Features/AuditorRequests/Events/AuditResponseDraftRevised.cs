using Cntryl.Portia;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     A draft or rejected response was revised into the next draft version. <paramref name="Change" /> is the complete
///     <see cref="AuditorResponseVersionView" /> of that version.
/// </summary>
[Discriminator("bdgrz.auditorrequests.audit-response-draft-revised", 1)]
public sealed record AuditResponseDraftRevised(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

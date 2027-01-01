using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     The materialization of an admitted comment as its own thread, at revision one. <paramref name="Change" /> repeats
///     the frozen <c>ChildAdmissionIntent</c>; the thread is identified by the comment id and never loads the request.
/// </summary>
[Discriminator("bdgrz.auditorrequests.auditor-request-comment-recorded", 1)]
public sealed record AuditorRequestCommentRecorded(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

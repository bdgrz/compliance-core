using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     The wording, scope, priority or due date of an open request was revised. <paramref name="Change" /> is the
///     complete <c>AuditorRequestTermsContent</c> after the revision.
/// </summary>
[Discriminator("bdgrz.auditorrequests.auditor-request-revised", 1)]
public sealed record AuditorRequestRevised(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

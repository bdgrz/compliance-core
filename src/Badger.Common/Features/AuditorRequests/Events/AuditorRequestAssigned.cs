using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     An open request was assigned. <paramref name="Change" /> is the complete <c>AuditorRequestTermsContent</c> after
///     the assignment.
/// </summary>
[Discriminator("bdgrz.auditorrequests.auditor-request-assigned", 1)]
public sealed record AuditorRequestAssigned(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

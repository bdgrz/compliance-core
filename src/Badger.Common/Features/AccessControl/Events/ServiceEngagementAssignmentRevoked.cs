using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     One actual assignment of an accepted service engagement revoked, or the whole engagement closed when
///     <paramref name="StaffMemberId" /> is null. <paramref name="Revision" /> is the engagement revision after it.
/// </summary>
[Discriminator("bdgrz.service-engagement.assignment-revoked", 1)]
public sealed record ServiceEngagementAssignmentRevoked(Uuid TenantId, Uuid OperationId, Uuid EngagementId,
    Uuid? StaffMemberId, string Reason, string Intent, ActorReference Actor, DateTimeOffset RecordedAt,
    OperationProvenance Operation, ulong Revision, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

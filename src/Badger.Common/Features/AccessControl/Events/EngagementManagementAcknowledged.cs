using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The immutable personal management acknowledgement of one engagement, materialized from the authorized personal
///     decision. The complete <see cref="EngagementManagementAcknowledgementView" /> is immutable content; the
///     acknowledgement identity is <paramref name="OperationId" />.
/// </summary>
[Discriminator("bdgrz.service-engagement.management-acknowledged", 1)]
public sealed record EngagementManagementAcknowledged(Uuid TenantId, Uuid OperationId,
    ImmutableContentRef AcknowledgementContent, OperationProvenance Operation, ulong Revision,
    ImmutableContentRef Intent, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

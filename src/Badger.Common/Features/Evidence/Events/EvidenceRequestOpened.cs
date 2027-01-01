using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Evidence.Events;

/// <summary>
///     Opens a request for one piece of evidence, owned by a member and due on a date. It is the native acceptance of
///     <see cref="OpenEvidenceRequest" /> and the request's revision one.
/// </summary>
[Discriminator("bdgrz.evidence.request.opened", 2)]
public sealed record EvidenceRequestOpened(Uuid TenantId, Uuid ProgramId, Uuid EvidenceRequestId,
    string Title, string Instructions, Uuid OwnerMemberId, DateOnly DueOn, Uuid? ControlId,
    ActorReference RequestedBy, DateTimeOffset OpenedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

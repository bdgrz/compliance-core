using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>Assigns the administrators team the restoration or registration admitted, waiting behind any earlier unfinished withdrawal.</summary>
[Discriminator("bdgrz.tenant-manager-guard.apply-administrator-assignment-restoration", 1)]
public sealed record ApplyAdministratorAssignmentRestoration(Uuid CommandId, SourceFactProof<TenantManagerRestorationAccepted> Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid MemberId, Uuid MemberEpisodeId, Uuid AssignmentId, ulong ExpectedAssignmentRevision)
    : IAdministratorTransitionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

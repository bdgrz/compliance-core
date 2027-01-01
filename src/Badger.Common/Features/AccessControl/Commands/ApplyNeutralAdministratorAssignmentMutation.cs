using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>Applies the original administrators-team removal the guard admitted as neutral.</summary>
[Discriminator("bdgrz.tenant-manager-guard.apply-neutral-administrator-assignment-mutation", 1)]
public sealed record ApplyNeutralAdministratorAssignmentMutation(Uuid CommandId, SourceFactProof<TenantManagerSourceMutationAdmitted> Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid MemberId, Uuid MemberEpisode, Uuid AssignmentId)
    : IAdministratorTransitionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

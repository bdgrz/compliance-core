using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>Settles the restoration once the source fact carrying its exact operation was applied, and restores availability only when current eligibility holds.</summary>
[Discriminator("bdgrz.tenant-manager-guard.complete-administrator-restoration", 1)]
public sealed record CompleteAdministratorRestoration(Uuid CommandId, CompleteAdministratorRestorationSourceProof Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid MemberId, Uuid MemberEpisode, ImmutableContentRef EligibilityProofs)
    : IAdministratorTransitionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

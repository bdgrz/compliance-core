using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>Settles the withdrawal once the source fact carrying its exact operation was applied.</summary>
[Discriminator("bdgrz.tenant-manager-guard.complete-administrator-withdrawal", 1)]
public sealed record CompleteAdministratorWithdrawal(Uuid CommandId, CompleteAdministratorWithdrawalSourceProof Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid MemberId, Uuid MemberEpisode)
    : IAdministratorTransitionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

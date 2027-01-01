using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>
///     Delivers an identity recovery challenge to its verified mailbox under the at-least-once challenge policy. The
///     mailbox is read from the address the source fact belongs to, so neither the command nor the process record
///     carries it.
/// </summary>
[Discriminator("bdgrz.email-challenge-delivery.deliver-recovery", 1)]
public sealed record DeliverRecoveryChallenge(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid ChallengeId)
    : IEmailChallengeDeliveryReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

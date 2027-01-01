using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.PolicyDistribution.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.PolicyDistribution.Commands;

/// <summary>
///     Applies one admitted participant result to the participant owner of <c>(CampaignId, PersonId)</c>.
///     <paramref name="Source" /> is the <see cref="PolicyParticipantResultAdmitted" /> fact; the receiver verifies it
///     by hydrating the campaign and applies exactly the frozen <c>ChildAdmissionIntent</c>. Exactly one native
///     acknowledgement, completion or waiver is raised, selected by <paramref name="ResultKind" />.
/// </summary>
[Discriminator("bdgrz.policy-campaign-participant.apply-policy-participant-result", 1)]
public sealed record ApplyPolicyParticipantResult(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid CampaignId, Uuid PersonId, CampaignParticipantResultKind ResultKind)
    : IRequest<ReceiverOutcome>, IPolicyCampaignReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.PolicyDistribution.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.PolicyDistribution.Commands;

/// <summary>
///     Settles one participant's closure use after the campaign's terminal fact. <paramref name="Source" /> is the
///     terminal <see cref="PolicyCampaignClosed" /> or <see cref="PolicyCampaignClosureCanceled" /> fact; the
///     disposition must match its kind. A settlement before any grant fences the key against late acquisition.
/// </summary>
[Discriminator("bdgrz.policy-campaign-participant.settle-campaign-closure-use", 1)]
public sealed record SettlePolicyCampaignParticipantCampaignClosureUse(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid SourceOwnerId, Uuid ReceivingOwnerId, Uuid PersonId, SourceUseSettlementDisposition Disposition)
    : ISourceUseSettlement, IPolicyCampaignReceiver
{
    /// <summary>The receiving owner whose exact accepted operation this use serves.</summary>
    [JsonIgnore]
    public Uuid CampaignId => ReceivingOwnerId;

    Uuid IIdentifiedRequest.RequestId => CommandId;
}

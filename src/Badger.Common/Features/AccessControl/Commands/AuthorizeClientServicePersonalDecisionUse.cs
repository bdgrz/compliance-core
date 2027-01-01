using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Acquires the exact complete service history and epoch a personal decision relies on for one personal engagement decision. <see cref="Source" /> is the accepted admission fact;
///     the receiver verifies it by hydrating the engagement owner and never trusts a caller-supplied policy value.
/// </summary>
[Discriminator("bdgrz.client-service-independence.authorize-client-service-personal-decision-use", 1)]
public sealed record AuthorizeClientServicePersonalDecisionUse(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid SourceOwnerId,
    Uuid SourceContentEventId, long ServiceEpoch, Uuid EngagementId)
    : ISourceUseAuthorization, IEngagementPersonalDecisionUse, IEngagementPersonalDecisionReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;

    /// <summary>The pinned nonnegative epoch in the shared source-use protocol.</summary>
    [JsonIgnore]
    public ulong ExpectedContentRevision => ServiceEpoch >= 0 ? (ulong)ServiceEpoch : ulong.MaxValue;
}

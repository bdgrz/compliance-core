using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Acquires the exact complete service history and epoch an acceptance or staff assignment relies on.
///     <see cref="Source" /> is the accepted root admission; the receiver verifies it by hydrating the engagement
///     owner and never trusts a caller-supplied policy value. A changed epoch rejects the whole operation.
/// </summary>
[Discriminator("bdgrz.client-service-independence.acquire-engagement-service-epoch", 1)]
public sealed record AcquireEngagementServiceEpoch(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid EngagementId,
    long ServiceEpoch)
    : ISourceUseAuthorization, IEngagementPersonalDecisionUse, IEngagementAcceptanceReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;

    Uuid ISourceUseAuthorization.SourceOwnerId => Uuid.Parse(Target.Resource, System.Globalization.CultureInfo.InvariantCulture);

    Uuid ISourceUseAuthorization.SourceContentEventId => Uuid.Empty;

    ulong ISourceUseAuthorization.ExpectedContentRevision => (ulong)ServiceEpoch;
}

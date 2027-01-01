using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Providers.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Providers.Commands;

/// <summary>
///     Materializes the immutable risk acceptance link from its admission on the gap. <see cref="Source" /> is the
///     admission fact; the receiver verifies it by hydrating the gap and never changes the gap.
/// </summary>
[Discriminator("bdgrz.provider-risk-acceptance.materialize-provider-risk-acceptance-link", 1)]
public sealed record MaterializeProviderRiskAcceptanceLink(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid GapId, Uuid LinkId) : IRequest<ReceiverOutcome>, IIdentifiedRequest, IProviderAssuranceReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

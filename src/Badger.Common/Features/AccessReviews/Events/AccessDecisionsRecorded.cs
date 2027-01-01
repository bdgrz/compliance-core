using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     The reviewer's decision on one item. <paramref name="DecisionsManifest" /> is the complete original decision
///     collection as verified content. A decision that belongs to a bulk batch names it in
///     <paramref name="DecisionBatchId" /> and stays hidden until the batch publishes
///     (<paramref name="PublicationRequired" />); a single decision names no batch and is visible at once.
/// </summary>
[Discriminator("bdgrz.access_review.decisions.recorded", 2)]
public sealed record AccessDecisionsRecorded(Uuid TenantId, Uuid CampaignId, Uuid ItemId, long Revision,
    ImmutableContentRef DecisionsManifest, OperationProvenance Operation, Uuid? DecisionBatchId,
    bool PublicationRequired, ImmutableContentRef Intent, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

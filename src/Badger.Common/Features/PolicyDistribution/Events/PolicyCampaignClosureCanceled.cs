using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.PolicyDistribution.Events;

/// <summary>
///     The pending closure can definitely never complete. The cancellation fences every delayed local finalization of
///     the generation and reopens result admission on the next generation.
/// </summary>
[Discriminator("bdgrz.policy-distribution-campaign.policy-campaign-closure-canceled", 1)]
public sealed record PolicyCampaignClosureCanceled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.PolicyDistribution.Events;

/// <summary>
///     The participant's applied results are held for the campaign closure. The use does not advance the public
///     participant revision; <paramref name="Revision" /> is the held revision.
/// </summary>
[Discriminator("bdgrz.policy-campaign-participant.policy-campaign-participant-campaign-closure-use-authorized", 1)]
public sealed record PolicyCampaignParticipantCampaignClosureUseAuthorized(EventStreamAddress Owner, long Revision,
    long Generation, ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, ISourceUseFact;

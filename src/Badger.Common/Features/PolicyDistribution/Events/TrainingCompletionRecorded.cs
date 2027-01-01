using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.PolicyDistribution.Events;

/// <summary>
///     A reviewed completion observation from <c>manual</c> evidence or an <c>lms_export</c> row, applied to the
///     participant owner. The evidence reference names the source artifact.
/// </summary>
[Discriminator("bdgrz.training_completion.recorded", 2)]
public sealed record TrainingCompletionRecorded(Uuid TenantId, Uuid CampaignId,
    Uuid CompletionId, Uuid PersonId, Uuid RequirementId, long RequirementVersion,
    DateOnly CompletedOn, string Source, string EvidenceReference, ActorReference Recorder,
    DateTimeOffset RecordedAt, OperationProvenance Operation, ImmutableContentRef Intent,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Events;

/// <summary>
///     A provider coverage gap was recorded as the first revision of its own owner. The complete
///     <see cref="ProviderCoverageGapContent" /> is immutable content; <paramref name="RequestId" /> is the gap id.
/// </summary>
[Discriminator("bdgrz.provider.coverage_gap.recorded", 1)]
public sealed record ProviderCoverageGapRecorded(Uuid TenantId, Uuid GapId, Uuid ProviderId, Uuid RequestId,
    long ProviderRevision, ImmutableContentRef ContentContent, ActorReference Actor, DateTimeOffset RecordedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

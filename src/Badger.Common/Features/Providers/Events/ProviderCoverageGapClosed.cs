using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Events;

/// <summary>
///     The open provider coverage gap was closed once, against a newer or different source. The complete
///     <see cref="ProviderCoverageGapClosureContent" /> is immutable content. A closure never erases an already
///     admitted risk link.
/// </summary>
[Discriminator("bdgrz.provider.coverage_gap.closed", 1)]
public sealed record ProviderCoverageGapClosed(Uuid TenantId, Uuid GapId, Uuid ProviderId, Uuid RequestId,
    long Revision, ImmutableContentRef ContentContent, ActorReference Actor, DateTimeOffset ClosedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

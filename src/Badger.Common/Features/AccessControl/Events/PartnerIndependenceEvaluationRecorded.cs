using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The immutable personal partner evaluation, materialized from the authorized personal decision. The complete
///     <see cref="PartnerIndependenceEvaluationView" /> and the ratified rules it relied on are immutable content; the
///     evaluation identity is <paramref name="OperationId" />.
/// </summary>
[Discriminator("bdgrz.service-engagement.partner-evaluation.recorded", 1)]
public sealed record PartnerIndependenceEvaluationRecorded(Uuid OperationId, ImmutableContentRef EvaluationContent,
    ImmutableContentRef RatifiedRulesContent, OperationProvenance Operation, ulong Revision,
    ImmutableContentRef Intent, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

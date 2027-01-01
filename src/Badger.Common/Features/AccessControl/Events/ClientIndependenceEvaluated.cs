using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The immutable historical preview of one admitted evaluation, materialized from the frozen intent only. The
///     complete <see cref="IndependenceEvaluationView" /> is immutable content; the preview never grants production
///     acceptance. The evaluation identity is <paramref name="OperationId" />.
/// </summary>
[Discriminator("bdgrz.independence.evaluated", 1)]
public sealed record ClientIndependenceEvaluated(Uuid TenantId, Uuid OperationId,
    ImmutableContentRef EvaluationContent, OperationProvenance Operation, ulong Revision, ImmutableContentRef Intent,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

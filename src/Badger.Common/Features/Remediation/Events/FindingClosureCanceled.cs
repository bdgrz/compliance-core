using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Commands;
namespace Badger.Features.Remediation.Events;

/// <summary>
///     A pending closure ended before it closed the finding. The fact is the local receiver fence: a delayed
///     <c>CompleteFindingClosure</c> sees it and does nothing, and only then are the action uses settled.
///     <paramref name="SourceProofs" /> is the failure proof.
/// </summary>
[Discriminator("bdgrz.finding-aggregate.finding-closure-canceled", 1)]
public sealed record FindingClosureCanceled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

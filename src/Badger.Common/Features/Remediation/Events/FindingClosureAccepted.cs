using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>
///     The root native acceptance of a closure decision. It seals action admission for <c>Generation</c> and
///     references the frozen <c>ClosureIntent</c>; the finding only closes once <see cref="FindingClosedV2" /> follows.
/// </summary>
[Discriminator("bdgrz.finding-aggregate.finding-closure-accepted", 1)]
public sealed record FindingClosureAccepted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, FindingClosureReviewBinding? Review = null)
    : DomainEvent, INativeOperationFact;

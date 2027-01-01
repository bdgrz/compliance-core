using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Exports.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The use of the client service history ended after the irreversible personal decision or after cancellation. A settlement before any grant fences the key against late acquisition.
/// </summary>
[Discriminator("bdgrz.client-service-independence.client-service-personal-decision-use-settled", 1)]
public sealed record ClientServicePersonalDecisionUseSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, ISourceUseFact;

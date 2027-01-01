using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The use of the ratification catalog ended after the irreversible personal decision or after cancellation. A settlement before any grant fences the key against late acquisition.
/// </summary>
[Discriminator("bdgrz.independence-rule-ratification-catalog.independence-rule-ratification-catalog-engagement-use-settled", 1)]
public sealed record IndependenceRuleRatificationCatalogEngagementUseSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, ISourceUseFact;

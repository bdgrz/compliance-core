using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.Remediation.Events;

/// <summary>
///     A completed corrective action is held for a finding closure. The use does not advance the public action
///     revision: <paramref name="Revision" /> is the held revision, and <paramref name="Generation" /> is the finding
///     generation the closure seals.
/// </summary>
[Discriminator("bdgrz.corrective-action.corrective-action-finding-closure-use-authorized", 1)]
public sealed record CorrectiveActionFindingClosureUseAuthorized(EventStreamAddress Owner, long Revision,
    long Generation, ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, ISourceUseFact;

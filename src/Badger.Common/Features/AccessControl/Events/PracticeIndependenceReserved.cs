using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A temporary exclusive reservation of one practice subject for one acceptance or staff assignment. It grants no
///     permanent authority: the wall exists only once <see cref="PracticeIndependenceCommitted" /> follows the
///     irreversible authorization. <paramref name="Revision" /> is the committed revision held, and the practice and
///     engagement are carried because the owner's reducer cannot read immutable content.
/// </summary>
[Discriminator("bdgrz.practice-independence-commitment.practice-independence-reserved", 1)]
public sealed record PracticeIndependenceReserved(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, string Practice, Uuid EngagementId)
    : DomainEvent, ISourceUseFact;

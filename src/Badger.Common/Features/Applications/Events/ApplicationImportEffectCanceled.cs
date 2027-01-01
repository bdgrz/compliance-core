using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Events;

/// <summary>
///     The target fence of a canceled batch. It is recorded even when the hold was never acquired, and blocks every
///     delayed reserve or apply of that batch locally.
/// </summary>
[Discriminator("bdgrz.declared_application.import_effect_canceled", 1)]
public sealed record ApplicationImportEffectCanceled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid BatchId, Uuid ApplicationId)
    : DomainEvent, INativeOperationFact;

using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Events;

/// <summary>
///     The source claim of one batch ends with the batch's exact terminal fact. A published batch adds its claims to
///     the source; a settlement before any admission fences the batch against a late claim.
/// </summary>
[Discriminator("bdgrz.application_import_source.settled", 1)]
public sealed record ApplicationImportSourceSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid BatchId,
    ApplicationImportDisposition Disposition) : DomainEvent, INativeOperationFact;

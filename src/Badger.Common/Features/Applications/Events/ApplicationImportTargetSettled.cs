using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Applications.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Events;

/// <summary>
///     The target hold ends with the batch's exact terminal fact. A published disposition promotes the frozen
///     candidate to the application's content without a second revision increment; a canceled or failed disposition
///     discards it. <paramref name="Revision" /> is the published content revision after the settlement.
/// </summary>
[Discriminator("bdgrz.declared_application.import_target_settled", 1)]
public sealed record ApplicationImportTargetSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid BatchId, Uuid ApplicationId,
    ApplicationImportDisposition Disposition) : DomainEvent, INativeOperationFact;

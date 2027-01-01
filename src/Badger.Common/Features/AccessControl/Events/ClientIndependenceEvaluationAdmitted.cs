using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The root native acceptance of a client independence preview on the service-epoch owner. It freezes the
///     complete preview intent at <paramref name="Revision" />, the service epoch at admission, and does not advance
///     the epoch. The preview itself is materialized later by <c>ClientIndependencePreviewProcess</c>.
/// </summary>
[Discriminator("bdgrz.client-service-independence.client-independence-evaluation-admitted", 1)]
public sealed record ClientIndependenceEvaluationAdmitted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

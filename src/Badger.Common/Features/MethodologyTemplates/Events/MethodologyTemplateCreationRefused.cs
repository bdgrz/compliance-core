using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;

namespace Badger.Features.MethodologyTemplates.Events;

/// <summary>Committed conflicting line creation refused this intent; only a still-held losing name generation was released.</summary>
[Discriminator("bdgrz.methodology-template-names.methodology-template-creation-refused", 1)]
public sealed record MethodologyTemplateCreationRefused(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef SourceProofs, OperationProvenance Operation,
    Uuid ClaimEventId, Uuid ExistingCreationEventId, bool ReleasedName, string Reason) : DomainEvent, INamedRecordFact
{
    ImmutableContentRef? Badger.Features.NativeOperations.Contracts.INativeOperationFact.FirstResponse => null;
}

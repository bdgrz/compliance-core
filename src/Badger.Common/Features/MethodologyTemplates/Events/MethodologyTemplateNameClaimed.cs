using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;

namespace Badger.Features.MethodologyTemplates.Events;

/// <summary>One normalized global template name was admitted for a line and frozen platform authoring intent.</summary>
[Discriminator("bdgrz.methodology-template-names.methodology-template-name-claimed", 1)]
public sealed record MethodologyTemplateNameClaimed(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, OperationProvenance Operation, ImmutableContentRef FirstResponse) : DomainEvent, INamedRecordFact
{
    ImmutableContentRef? INamedRecordFact.SourceProofs => null;
}

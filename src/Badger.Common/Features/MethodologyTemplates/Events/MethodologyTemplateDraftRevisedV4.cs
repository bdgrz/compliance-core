using Cntryl.Portia;
using Badger.Features.Proofs.Models;

namespace Badger.Features.MethodologyTemplates.Events;

/// <summary>One separate draft revision fixes its original methodology entry snapshot and author.</summary>
[Discriminator("bdgrz.methodologytemplates.methodology-template-draft-revised", 4)]
public sealed record MethodologyTemplateDraftRevisedV4(Uuid TemplateId, Uuid DraftId, long Revision,
    ImmutableContentRef EntriesContent, IReadOnlyList<string> EntryKeys, Uuid RevisedBy) : DomainEvent;

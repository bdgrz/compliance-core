using Cntryl.Portia;
using Badger.Features.Proofs.Models;

namespace Badger.Features.MethodologyTemplates.Events;

/// <summary>The line start opened one separate draft with its exact immutable initial entries.</summary>
[Discriminator("bdgrz.methodology-templates.methodology-template-draft-opened", 1)]
public sealed record MethodologyTemplateDraftOpened(Uuid TemplateId, Uuid DraftId, Uuid StartEventId, long BasedOnVersion,
    ImmutableContentRef EntriesContent, IReadOnlyList<string> EntryKeys) : DomainEvent;

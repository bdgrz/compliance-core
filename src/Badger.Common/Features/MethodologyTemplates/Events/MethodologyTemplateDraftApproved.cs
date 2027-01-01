using Cntryl.Portia;
using Badger.Features.Proofs.Models;

namespace Badger.Features.MethodologyTemplates.Events;

/// <summary>A third person approved the immutable independently accepted revision.</summary>
[Discriminator("bdgrz.methodology-templates.methodology-template-draft-approved", 1)]
public sealed record MethodologyTemplateDraftApproved(Uuid TemplateId, Uuid DraftId, long Revision,
    ImmutableContentRef EntriesContent, Uuid ApprovedBy) : DomainEvent;

using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;

namespace Badger.Features.MethodologyTemplates.Commands;

/// <summary>Opens only the separate draft selected by an exact committed line-start fact.</summary>
[Discriminator("bdgrz.methodology-templates.open-methodology-template-draft", 1)]
public sealed record OpenMethodologyTemplateDraft(Uuid TemplateId, Uuid DraftId, NativeFactReference Source,
    ulong SourcePosition, Uuid CommandId) : IRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

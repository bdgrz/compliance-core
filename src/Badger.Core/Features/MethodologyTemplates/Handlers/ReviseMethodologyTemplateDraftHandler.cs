using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.MethodologyTemplates.Commands;
namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class ReviseMethodologyTemplateDraftHandler(MethodologyTemplateOperations operations) : IRequestHandler<ReviseMethodologyTemplateDraft>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseMethodologyTemplateDraft> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TemplateId, request.CommandId, nameof(ReviseMethodologyTemplateDraft),
            request.ExpectedRevision, (owner, member) => owner.PrepareRevise(request.ExpectedRevision),
            (rules, member, display, at) => rules.ReviseDraft(request.ExpectedRevision, request.Content, request.ChangeNotes, member, display, at), ct);
    }
}

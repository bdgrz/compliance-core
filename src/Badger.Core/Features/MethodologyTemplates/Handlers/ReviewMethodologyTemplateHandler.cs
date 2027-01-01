using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.MethodologyTemplates.Commands;
namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class ReviewMethodologyTemplateHandler(MethodologyTemplateOperations operations) : IRequestHandler<ReviewMethodologyTemplate>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviewMethodologyTemplate> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TemplateId, request.CommandId, nameof(ReviewMethodologyTemplate),
            null, (owner, member) => owner.PrepareReview(request.Version, member),
            (rules, member, display, at) => rules.ReviewDraft(rules.Revision, request.Outcome, request.Comments, member, display, at), ct);
    }
}

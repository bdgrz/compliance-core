using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.MethodologyTemplates.Commands;
namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class ApproveMethodologyTemplateVersionHandler(MethodologyTemplateOperations operations) : IRequestHandler<ApproveMethodologyTemplateVersion>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ApproveMethodologyTemplateVersion> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TemplateId, request.CommandId, nameof(ApproveMethodologyTemplateVersion),
            null, (owner, member) => owner.PreparePublish(request.Version, member),
            (rules, member, display, at) => rules.ApproveVersion(rules.Revision, request.ApprovalRationale, member, display, at), ct);
    }
}

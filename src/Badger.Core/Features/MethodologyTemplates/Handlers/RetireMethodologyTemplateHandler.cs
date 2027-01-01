using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.MethodologyTemplates.Commands;
namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class RetireMethodologyTemplateHandler(MethodologyTemplateOperations operations) : IRequestHandler<RetireMethodologyTemplate>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RetireMethodologyTemplate> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TemplateId, request.CommandId, nameof(RetireMethodologyTemplate),
            request.ExpectedRevision, (owner, member) => owner.PrepareRetire(request.ExpectedRevision),
            (rules, member, display, at) => rules.Retire(request.ExpectedRevision, request.EffectiveOn, request.Rationale, member, display, at), ct);
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Queries;
using Badger.Features.Applications;
namespace Badger.Features.Applications;

public sealed class PreviewApplicationChangeMcpInputHandler(IRequestBus bus)
    : IRequestHandler<PreviewApplicationChangeMcpInput, ApplicationChangePreview>
{
    public ValueTask<Result<ApplicationChangePreview>> HandleAsync(
        IRequestContext<PreviewApplicationChangeMcpInput> context, CancellationToken ct)
    {
        var input = context.Request;
        var request = new PreviewApplicationChange(input.TenantId, input.ApplicationId,
            input.ExpectedApplicationRevision, input.ChangeKind, input.Name, input.Purpose,
            input.OwnerReference, input.Classification, input.SystemOwnerPersonId,
            input.AccessOwnerPersonId, input.ApplicationKind, input.Criticality)
        {
            ClassificationIntent = input.ClassificationIntent,
            SystemOwnerIntent = input.SystemOwnerIntent,
            AccessOwnerIntent = input.AccessOwnerIntent,
        };
        // The original request retains its full authorization and aggregate execution pipeline.
        return bus.DispatchAsync(request, (RequestDispatchContext)context, ct);
    }
}

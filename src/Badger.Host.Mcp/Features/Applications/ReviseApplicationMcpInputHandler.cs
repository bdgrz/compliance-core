using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.Applications;
namespace Badger.Features.Applications;

/// <summary>
///     Forwards the MCP shape to the one canonical <see cref="ReviseApplication" /> command: the command id is the
///     same typed logical identity on both, and the setter-based field presence is restored on the forwarded command.
/// </summary>
public sealed class ReviseApplicationMcpInputHandler(IRequestBus bus) : IRequestHandler<ReviseApplicationMcpInput>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseApplicationMcpInput> context, CancellationToken ct)
    {
        var input = context.Request;
        var request = new ReviseApplication(input.CommandId, input.TenantId, input.ApplicationId,
            input.ExpectedRevision, input.Name, input.Purpose, input.OwnerReference, input.Classification,
            input.SystemOwnerPersonId, input.AccessOwnerPersonId, input.IsRestricted, input.ApplicationKind,
            input.Criticality)
        {
            ClassificationIntent = input.ClassificationIntent,
            SystemOwnerIntent = input.SystemOwnerIntent,
            AccessOwnerIntent = input.AccessOwnerIntent,
        };
        // The original request retains its full authorization and aggregate execution pipeline.
        return bus.DispatchAsync(request, (RequestDispatchContext)context, ct);
    }
}

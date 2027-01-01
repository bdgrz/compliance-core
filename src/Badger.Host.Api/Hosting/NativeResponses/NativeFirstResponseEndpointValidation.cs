using Cntryl.Portia;
using Microsoft.AspNetCore.Routing;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Hosting.NativeResponses;

/// <summary>Rejects a generated mutation endpoint that omits the native transport contract marker.</summary>
public sealed class NativeFirstResponseEndpointValidation(IEnumerable<EndpointDataSource> sources) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        Validate(sources.SelectMany(static source => source.Endpoints));
        return Task.CompletedTask;
    }
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public static void Validate(IEnumerable<Endpoint> endpoints)
    {
        foreach (var endpoint in endpoints)
        {
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;
            if (endpoint.Metadata.GetMetadata<PortiaOpenApiOperation>() is null || methods is null ||
                !methods.Any(static method => method is "POST" or "PUT" or "PATCH" or "DELETE"))
                continue;
            if (endpoint.Metadata.GetMetadata<NativeFirstResponseEndpoint>() is null)
                throw new InvalidOperationException("Every generated mutation endpoint must install its native first-response result contract: " + endpoint.DisplayName);
        }
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.Workforce.Services;

/// <summary>Checks that a service identity's owner is a recorded person or an active team.</summary>
static class ServiceIdentityOwners
{
    public static async ValueTask<RequestError?> ValidateAsync(IAggregateReader reader,
        Uuid tenantId, string ownerKind, Uuid ownerId, CancellationToken ct)
    {
        var exists = ownerKind switch
        {
            "person" => (await reader.HydrateAsync(new Person(tenantId, ownerId), ct)
                .ConfigureAwait(false)).IsCreated,
            "team" => (await reader.HydrateAsync(new Team(tenantId, ownerId), ct)
                .ConfigureAwait(false)).IsActive,
            _ => true,
        };
        return exists
            ? null
            : new RequestError(RequestErrorKind.Validation,
                "The service identity owner must be a recorded person or an active team of this organization.");
    }
}

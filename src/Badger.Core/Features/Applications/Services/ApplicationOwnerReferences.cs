using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.Applications.Services;

/// <summary>Checks that named application owners are workforce people in the same tenant.</summary>
static class ApplicationOwnerReferences
{
    public static async ValueTask<RequestError?> ValidateAsync(IAggregateReader reader,
        Uuid tenantId, Uuid? systemOwnerPersonId, Uuid? accessOwnerPersonId,
        CancellationToken ct)
    {
        if (!await ExistsAsync(reader, tenantId, systemOwnerPersonId, ct).ConfigureAwait(false))
            return new RequestError(RequestErrorKind.Validation,
                "The system owner must be a recorded workforce person in this tenant.");
        if (!await ExistsAsync(reader, tenantId, accessOwnerPersonId, ct).ConfigureAwait(false))
            return new RequestError(RequestErrorKind.Validation,
                "The access owner must be a recorded workforce person in this tenant.");
        return null;
    }

    static async ValueTask<bool> ExistsAsync(IAggregateReader reader, Uuid tenantId,
        Uuid? personId, CancellationToken ct) =>
        personId is not { } id ||
        (await reader.HydrateAsync(new Person(tenantId, id), ct).ConfigureAwait(false)).IsCreated;
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Services;

/// <summary>Checks that a relationship's person, manager, and sponsor are recorded people of the tenant.</summary>
static class WorkRelationshipReferences
{
    public static async ValueTask<RequestError?> ValidateAsync(IAggregateReader reader,
        Uuid tenantId, Uuid personId, WorkRelationshipTerms terms, CancellationToken ct)
    {
        foreach (var (id, role) in new (Uuid? Id, string Role)[]
                 {
                     (personId, "person"), (terms.ManagerPersonId, "manager"),
                     (terms.SponsorPersonId, "sponsor"),
                 })
        {
            if (id is not { } value)
                continue;
            var person = await reader.HydrateAsync(new Person(tenantId, value), ct)
                .ConfigureAwait(false);
            if (!person.IsCreated)
                return new RequestError(RequestErrorKind.Validation,
                    $"The work relationship {role} must be a recorded person of this organization.");
        }
        return null;
    }
}

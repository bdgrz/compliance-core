using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Events;
namespace Badger.Features.AdvisorCollaboration.Projections;

public interface IAdvisorHandoffDirectoryProjection : IProjectionStore
{
    /// <summary>
    ///     Applies one handoff fact. <paramref name="selection" /> is the verified content selection of a creation or
    ///     selection revision and null for every other fact.
    /// </summary>
    ValueTask ApplyAsync(DomainEvent domainEvent, IReadOnlyList<AdvisorRecordVersion>? selection,
        CancellationToken ct = default);
}

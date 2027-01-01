using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Incidents.Aggregates;
namespace Badger.Features.Incidents.Models;

/// <summary>Verified current handling and assessment identities without live narrative bodies.</summary>
public sealed record ComplianceIncidentReadAuthority(ComplianceIncident Owner, ComplianceIncidentCurrentAuthority Authority);

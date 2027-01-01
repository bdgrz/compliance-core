using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Projections;

/// <summary>The last accepted roster version of a relationship, compared to observe changes.</summary>
public sealed record RosterRelationshipSnapshot(Uuid TenantId, Uuid RelationshipId, Uuid PersonId,
    string SourceWorkerId, long Revision, WorkRelationshipTerms Terms);

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessReviews.Models;

/// <summary>The frozen identity of an accepted population: what was observed, where, when, and how.</summary>
public sealed record AccessPopulationHeader(Uuid PopulationId, Uuid ApplicationId,
    Uuid SystemInstanceId, long SystemInstanceRevision, DateTimeOffset ObservedAt,
    string SourceKind, string Source, string Attestation);

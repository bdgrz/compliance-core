using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>
///     The authored resolution decision frozen at admission: the normalized explanation, the exact response selection
///     (equal to every current response of the request: neither discarded nor superseded) and the attributable resolver.
/// </summary>
public sealed record AuditorResolutionDecision(Uuid DecisionId, Uuid ProgramId, string Resolution,
    IReadOnlyList<Uuid> ResponseIds, Uuid ResolverMemberId, ActorReference ResolvedBy, DateTimeOffset DecidedAt);

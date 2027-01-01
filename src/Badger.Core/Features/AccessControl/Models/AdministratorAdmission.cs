using Cntryl.Portia;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SourceFacts.Readers;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     One route-determined administrator admission: the authored command, the resolved member episode and the
///     source owner it will mutate. <paramref name="Bind" /> runs the source preflight against current guard state
///     and returns the revisions the durable intent pins. System current-episode inputs set
///     <paramref name="ResolveCurrentEpisode" /> so an accepted retry keeps its original episode.
/// </summary>
public sealed record AdministratorAdmission(Uuid CommandId, Uuid TenantId, string CommandKind, ActorReference Actor,
    string AuthoredIntentSha256, DateTimeOffset AcceptedAt, Uuid MemberId, Uuid MemberEpisodeId,
    EventStreamAddress SourceOwner, Uuid? AssignmentId, long AuthoredRevision,
    Func<TenantManagerGuard, Result<AdministratorSourceBinding>> Bind, bool ResolveCurrentEpisode = false);

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Projections;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Handlers;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>
///     A verified resolution: the authoritative request, its accepted resolution fact, the frozen resolution intent and
///     the authored decision. Exactly one of <paramref name="Error" /> and the verified parts is set.
/// </summary>
public sealed record AuditorRequestResolution(RequestError? Error, AuditorRequest? Request, ClosureIntent? Intent,
    AuditorResolutionDecision? Decision, Uuid TenantId, AuditorRequestHistorySnapshot? History = null)
{
    /// <summary>A failed verification.</summary>
    public static AuditorRequestResolution Failed(RequestError error) => new(error, null, null, null, Uuid.Empty);
}

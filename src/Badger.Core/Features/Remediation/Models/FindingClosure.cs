using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Remediation.Aggregates;
namespace Badger.Features.Remediation.Models;

/// <summary>
///     A verified closure: the authoritative finding, its accepted closure fact, the frozen closure intent and the
///     authored decision. Exactly one of <paramref name="Error" /> and the verified parts is set.
/// </summary>
public sealed record FindingClosure(RequestError? Error, FindingAggregate? Finding, NativeOperations.Models.ClosureIntent? Intent,
    ClosureDecision? Decision, Uuid TenantId, FindingHistorySnapshot? History = null)
{
    /// <summary>A failed verification.</summary>
    public static FindingClosure Failed(RequestError error) => new(error, null, null, null, Uuid.Empty);
}

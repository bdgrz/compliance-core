using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Projections;

/// <summary>A captured read-side finding inventory; this is never retained as aggregate command state.</summary>
public sealed class FindingReadSnapshot(
    IReadOnlyList<FindingView> findings,
    IReadOnlyDictionary<Uuid, IReadOnlyList<FindingClosureView>> closures)
{
    /// <summary>Every finding of the program, oldest first.</summary>
    public IReadOnlyList<FindingView> Findings { get; } = findings;

    /// <summary>True when the program has this finding.</summary>
    public bool Contains(Uuid findingId) => Findings.Any(finding => finding.FindingId == findingId);

    /// <summary>The finding, or null.</summary>
    public FindingView? Read(Uuid findingId) => Findings.FirstOrDefault(finding => finding.FindingId == findingId);

    /// <summary>Every closure the finding recorded, across reopened generations.</summary>
    public IReadOnlyList<FindingClosureView> ReadClosures(Uuid findingId) => closures.GetValueOrDefault(findingId) ?? [];
}

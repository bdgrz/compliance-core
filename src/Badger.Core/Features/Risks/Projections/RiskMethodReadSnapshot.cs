using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Projections;

/// <summary>Verified read composition; publication history is never command-owner state.</summary>
public sealed record RiskMethodReadSnapshot(IReadOnlyList<RiskMethodVersionView> Versions,
    IReadOnlyList<RiskMethodVersionPublished> Facts)
{
    public long PublishedVersion => Versions.Count;
    public RiskMethodVersionView? Current => Versions.Count == 0 ? null : Versions[^1];
    public RiskMethodVersionView? GetVersion(long version) => version > 0 && version <= Versions.Count ? Versions[(int)version - 1] : null;
    public RiskMethodVersionView? Find(Cntryl.Portia.Uuid id) => Versions.FirstOrDefault(version => version.MethodVersionId == id);
}

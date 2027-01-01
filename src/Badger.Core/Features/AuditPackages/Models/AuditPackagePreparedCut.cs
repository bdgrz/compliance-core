using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditPackages.Aggregates;
namespace Badger.Features.AuditPackages.Models;

/// <summary>One unpublished preparation is valid only at the exact source prefix it verified.</summary>
sealed record AuditPackagePreparedCut(EventStreamAddress Owner, ulong Version, ulong Position, string Digest)
{
    public static AuditPackagePreparedCut Capture(AuditPackageManifest owner) =>
        new(owner.Stream, owner.Version, owner.CommittedStreamPosition, owner.ReplayCut.Digest);
    public bool Matches(AuditPackageManifest owner) => owner.Stream == Owner && owner.Version == Version &&
        owner.CommittedStreamPosition == Position && owner.ReplayCut.Digest == Digest;
}

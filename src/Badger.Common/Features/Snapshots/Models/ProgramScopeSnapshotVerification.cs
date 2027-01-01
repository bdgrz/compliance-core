using Cntryl.Portia;
namespace Badger.Features.Snapshots.Models;

public sealed record ProgramScopeSnapshotVerification(Uuid TenantId, Uuid SnapshotId,
    bool Verified, SnapshotSourceCheck Snapshot, SnapshotSourceCheck ProgramRevision,
    SnapshotSourceCheck ApprovedBoundaryVersion);

using Cntryl.Portia;
namespace Badger.Features.Snapshots.Models;

public sealed record ProgramScopeSnapshotManifestRegeneration(Uuid TenantId, Uuid SnapshotId,
    string CanonicalManifest, string ContentSha256);

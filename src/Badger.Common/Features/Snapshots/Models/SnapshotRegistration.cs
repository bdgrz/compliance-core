using Cntryl.Portia;
namespace Badger.Features.Snapshots.Models;

public sealed record SnapshotRegistration(Uuid SnapshotId, string ContentSha256);

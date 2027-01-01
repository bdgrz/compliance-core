using Cntryl.Portia;
using Badger.Features.Snapshots.Contracts;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Queries;

[Discriminator("bdgrz.snapshot.get", 1)]
public sealed record GetSnapshot(Uuid TenantId, Uuid SnapshotId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<SnapshotView>, ISnapshotProgramReadRequest, ICallable;

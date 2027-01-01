using Cntryl.Portia;
using Badger.Features.Snapshots.Contracts;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Commands;

[Discriminator("bdgrz.snapshot.program_scope.manifest_regenerate", 1)]
public sealed record RegenerateProgramScopeSnapshotManifest(Uuid TenantId, Uuid SnapshotId)
    : IRequest<ProgramScopeSnapshotManifestRegeneration>, ISnapshotProgramResourceRequest, ICallable, IReadOnlyRequest;

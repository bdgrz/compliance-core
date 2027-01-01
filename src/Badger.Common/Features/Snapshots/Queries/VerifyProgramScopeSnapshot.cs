using Cntryl.Portia;
using Badger.Features.Snapshots.Contracts;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Queries;

[Discriminator("bdgrz.snapshot.program_scope.verify", 1)]
public sealed record VerifyProgramScopeSnapshot(Uuid TenantId, Uuid SnapshotId)
    : IReadOnlyRequest, IRequest<ProgramScopeSnapshotVerification>, ISnapshotProgramReadRequest, ICallable;

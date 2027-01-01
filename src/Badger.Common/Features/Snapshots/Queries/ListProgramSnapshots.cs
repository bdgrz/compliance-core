using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Queries;

[Discriminator("bdgrz.snapshot.program.list", 1)]
public sealed record ListProgramSnapshots(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<SnapshotView>>, IProgramReadRequest, ICallable;

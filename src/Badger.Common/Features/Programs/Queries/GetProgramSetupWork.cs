using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.program.setup-work.get", 1)]
public sealed record GetProgramSetupWork(Uuid TenantId, Uuid ProgramId,
    int? BoundaryLimit = null, string? BoundaryCursor = null,
    long? MinimumProgramRevision = null, Uuid? BoundaryId = null,
    long? MinimumBoundaryRevision = null)
    : IReadOnlyRequest, IRequest<ProgramSetupWorkView>, IProgramReadRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.program.get", 1)]
public sealed record GetProgram(Uuid TenantId, Uuid ProgramId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ProgramView>, IProgramReadRequest, ICallable;

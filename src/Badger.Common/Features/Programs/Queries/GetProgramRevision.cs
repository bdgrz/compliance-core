using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.program.revision.get", 1)]
public sealed record GetProgramRevision(Uuid TenantId, Uuid ProgramId, long Revision)
    : IReadOnlyRequest, IRequest<ProgramRevisionView>, IProgramReadRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.Programs.Services;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Handlers;

public sealed class CreateProgramHandler(ProgramOperations operations) : IRequestHandler<CreateProgram, ProgramRegistration>
{
    public ValueTask<Result<ProgramRegistration>> HandleAsync(IRequestContext<CreateProgram> context, CancellationToken ct) =>
        operations.CreateAsync(context, ct);
}

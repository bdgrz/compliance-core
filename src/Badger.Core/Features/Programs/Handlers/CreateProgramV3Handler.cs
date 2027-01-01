using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Services;
using Cntryl.Portia;

namespace Badger.Features.Programs.Handlers;

public sealed class CreateProgramV3Handler(ProgramNamedOperations operations)
    : IRequestHandler<CreateProgramV3, ProgramRegistration>
{
    public ValueTask<Result<ProgramRegistration>> HandleAsync(IRequestContext<CreateProgramV3> context,
        CancellationToken ct) => operations.CreateAsync(context, ct);
}

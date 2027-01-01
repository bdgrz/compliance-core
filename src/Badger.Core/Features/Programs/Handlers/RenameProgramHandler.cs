using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Services;
using Cntryl.Portia;

namespace Badger.Features.Programs.Handlers;

public sealed class RenameProgramHandler(ProgramNamedOperations operations) : IRequestHandler<RenameProgram>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RenameProgram> context, CancellationToken ct) =>
        operations.RenameAsync(context, ct);
}

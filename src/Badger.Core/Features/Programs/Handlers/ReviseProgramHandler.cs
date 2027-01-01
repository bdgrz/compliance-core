using Cntryl.Portia;
using Badger.Features.Programs.Services;
using Badger.Features.Programs.Commands;
namespace Badger.Features.Programs.Handlers;

public sealed class ReviseProgramHandler(ProgramOperations operations) : IRequestHandler<ReviseProgram>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseProgram> context, CancellationToken ct) =>
        operations.ReviseAsync(context, ct);
}

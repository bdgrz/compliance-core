using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Services;
using Cntryl.Portia;

namespace Badger.Features.Programs.Handlers;

public sealed class ReviseProgramTargetsHandler(ProgramNamedOperations operations)
    : IRequestHandler<ReviseProgramTargets>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseProgramTargets> context, CancellationToken ct) =>
        operations.ReviseTargetsAsync(context, ct);
}

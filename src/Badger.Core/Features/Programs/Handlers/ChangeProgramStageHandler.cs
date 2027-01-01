using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Services;
using Cntryl.Portia;

namespace Badger.Features.Programs.Handlers;

public sealed class ChangeProgramStageHandler(ProgramNamedOperations operations) : IRequestHandler<ChangeProgramStage>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ChangeProgramStage> context, CancellationToken ct) =>
        operations.ChangeStageAsync(context, ct);
}

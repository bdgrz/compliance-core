using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Handlers;

public sealed class ChangePersonDetailsHandler(PersonOperations operations) : IRequestHandler<ChangePersonDetails, UnitResult>
{
    public ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<ChangePersonDetails> context, CancellationToken ct) =>
        operations.ChangeDetailsAsync(context, ct);
}

using Cntryl.Portia;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Commands;
namespace Badger.Features.Programs.Handlers;

public sealed class ReviseClientServiceHandler(ProductClientServiceOperations operations) : IRequestHandler<ReviseClientService>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseClientService> context, CancellationToken ct) =>
        operations.ReviseAsync(context, ct);
}

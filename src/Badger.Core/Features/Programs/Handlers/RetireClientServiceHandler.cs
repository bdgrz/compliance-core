using Cntryl.Portia;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Commands;
namespace Badger.Features.Programs.Handlers;

public sealed class RetireClientServiceHandler(ProductClientServiceOperations operations) : IRequestHandler<RetireClientService>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RetireClientService> context, CancellationToken ct) =>
        operations.RetireAsync(context, ct);
}

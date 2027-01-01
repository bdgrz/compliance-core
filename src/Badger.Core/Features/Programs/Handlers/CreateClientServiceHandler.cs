using Cntryl.Portia;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Commands;
namespace Badger.Features.Programs.Handlers;

public sealed class CreateClientServiceHandler(ProductClientServiceOperations operations) : IRequestHandler<CreateClientService, ClientServiceRegistration>
{
    public ValueTask<Result<ClientServiceRegistration>> HandleAsync(IRequestContext<CreateClientService> context, CancellationToken ct) =>
        operations.CreateAsync(context, ct);
}

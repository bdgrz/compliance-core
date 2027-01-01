using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Services;
using Cntryl.Portia;
namespace Badger.Features.Tenants.Handlers;

public sealed class GrantPlatformOperatorHandler(PlatformOperatorOperations operations) : IRequestHandler<GrantPlatformOperator>
{
    public ValueTask<Result> HandleAsync(IRequestContext<GrantPlatformOperator> context, CancellationToken ct) =>
        operations.GrantAsync(context, ct);
}

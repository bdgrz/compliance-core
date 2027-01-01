using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Services;
using Cntryl.Portia;
namespace Badger.Features.Tenants.Handlers;

public sealed class RevokePlatformOperatorHandler(PlatformOperatorOperations operations) : IRequestHandler<RevokePlatformOperator>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RevokePlatformOperator> context, CancellationToken ct) =>
        operations.RevokeAsync(context, ct);
}

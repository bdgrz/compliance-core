using Cntryl.Portia;
using Badger.Features.Tenants.Contracts;
namespace Badger.Tests.Features.Tenants.Tests;

sealed class FixedOperatorAccess(params Uuid[] userIds) : IPlatformOperatorAccess
{
    public bool AllowAll { get; init; }

    public ValueTask<bool> IsOperatorAsync(Uuid userId, CancellationToken ct = default) =>
        ValueTask.FromResult(AllowAll || userIds.Contains(userId));
}

using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Services;
using Cntryl.Portia;

namespace Badger.Features.Tenants.Handlers;

/// <summary>Starts one replacement-first primary release.</summary>
public sealed class ReleasePlatformPrimaryHandler(PlatformPrimaryOperations operations) : IRequestHandler<ReleasePlatformPrimary>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReleasePlatformPrimary> context, CancellationToken ct) => operations.ReleaseAsync(context, ct);
}

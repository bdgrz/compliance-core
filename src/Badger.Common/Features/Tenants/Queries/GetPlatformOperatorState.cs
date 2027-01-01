using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Cntryl.Portia;

namespace Badger.Features.Tenants.Queries;

/// <summary>Reads exact per-user and primary-owner state to prepare conditional operator changes.</summary>
[Discriminator("bdgrz.platform.operator.state.get", 1)]
public sealed record GetPlatformOperatorState(Uuid UserId)
    : IReadOnlyRequest, IRequest<PlatformOperatorStateView>, ICallable, IPlatformOperatorRequest;

using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Tests.Features.AccessControl.Tests;
namespace Badger.Tests.Testing;

sealed class FixedMemberAccessEligibility(bool eligible) : IMemberAccessEligibility
{
    public Uuid MembershipEpisodeId { get; init; } = Uuid.Empty;

    public ValueTask<bool> IsEligibleAsync(Uuid tenantId, Uuid userId,
        CancellationToken ct = default) => ValueTask.FromResult(eligible);

    public ValueTask<Uuid?> GetMembershipEpisodeIdAsync(Uuid tenantId, Uuid memberId,
        CancellationToken ct = default) =>
        ValueTask.FromResult<Uuid?>(eligible ? MembershipEpisodeId : null);
}

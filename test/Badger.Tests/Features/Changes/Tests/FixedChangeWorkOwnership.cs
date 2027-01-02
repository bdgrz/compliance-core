using Cntryl.Portia;
using Badger.Features.Changes.Readers;
namespace Badger.Tests.Features.Changes.Tests;

/// <summary>Answers every work ownership question with one result and keeps the work it was asked about.</summary>
sealed class FixedChangeWorkOwnership(Result answer) : IChangeImpactWorkOwnershipReader
{
    public IReadOnlyCollection<Uuid> Asked { get; private set; } = [];

    public ValueTask<Result> ConfirmOwnedByProgramAsync(Uuid tenantId, Uuid programId,
        IReadOnlyCollection<Uuid> workItemIds, CancellationToken ct = default)
    {
        Asked = workItemIds;
        return ValueTask.FromResult(answer);
    }
}

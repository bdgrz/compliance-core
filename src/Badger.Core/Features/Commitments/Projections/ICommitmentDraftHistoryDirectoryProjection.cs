using Cntryl.Portia;
namespace Badger.Features.Commitments.Projections;

public interface ICommitmentDraftHistoryDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}

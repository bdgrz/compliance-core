using Cntryl.Portia;
namespace Badger.Features.Commitments.Projections;

public interface ICommitmentDraftDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}

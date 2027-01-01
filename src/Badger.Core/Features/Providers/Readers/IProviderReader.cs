using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Readers;

public interface IProviderReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default);
    ValueTask<ProviderView?> GetAsync(Uuid tenantId, Uuid providerId, CancellationToken ct = default);
    ValueTask<ProviderView?> GetRevisionAsync(Uuid tenantId, Uuid providerId, long revision, CancellationToken ct = default);
    ValueTask<Page<ProviderView>> ListAsync(Uuid tenantId, int limit, string? cursor, CancellationToken ct = default);
    ValueTask<Page<ProviderView>> ListRevisionsAsync(Uuid tenantId, Uuid providerId, int limit, string? cursor, CancellationToken ct = default);
}

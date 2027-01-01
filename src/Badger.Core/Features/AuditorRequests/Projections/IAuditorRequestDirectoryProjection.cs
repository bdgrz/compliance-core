using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AuditorRequests.Events;
namespace Badger.Features.AuditorRequests.Projections;

public interface IAuditorRequestDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(AuditorRequestRecorded fact, CancellationToken ct = default);
    ValueTask ApplyAsync(AuditorSampleSelectionAdmitted fact, CancellationToken ct = default);
}

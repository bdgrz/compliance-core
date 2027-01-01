using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AuditPackages.Events;
namespace Badger.Features.AuditPackages.Projections;

public interface IAuditPackageDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(AuditPackageCreated fact, CancellationToken ct = default);
}

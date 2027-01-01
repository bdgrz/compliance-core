using Cntryl.Portia;
namespace Badger.Features.Examinations.Projections;

public interface IExaminationEngagementDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}

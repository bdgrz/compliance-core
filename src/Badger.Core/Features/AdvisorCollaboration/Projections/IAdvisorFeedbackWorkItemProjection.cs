using Cntryl.Portia;
namespace Badger.Features.AdvisorCollaboration.Projections;

public interface IAdvisorFeedbackWorkItemProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}

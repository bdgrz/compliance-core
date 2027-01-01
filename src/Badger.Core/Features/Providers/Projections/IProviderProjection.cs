using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Projections;

public interface IProviderProjection : IProjectionStore
{
    /// <summary>Projects an applied provider fact with the complete normalized content it references.</summary>
    ValueTask ApplyAsync(DomainEvent domainEvent, ProviderContent content, CancellationToken ct = default);
}

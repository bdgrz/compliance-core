using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Readers;

public interface IAccessGrantDirectory
{
    ValueTask<AccessGrantSetView> ListAsync(Uuid tenantId, CancellationToken ct = default);

    ValueTask<AccessGrantView?> GetAsync(Uuid tenantId, Uuid grantId, CancellationToken ct = default);

    /// <summary>Returns the member episode bound to a direct grant, or null for legacy or team grants.</summary>
    ValueTask<Uuid?> GetMembershipEpisodeIdAsync(Uuid tenantId, Uuid grantId,
        CancellationToken ct = default) => ValueTask.FromResult<Uuid?>(null);

    ValueTask<IReadOnlySet<Uuid>> FindPendingRevocationsAsync(Uuid tenantId, IReadOnlySet<Uuid> grantIds,
        CancellationToken ct = default);
}

public sealed record ProgramAccessVisibility(bool OrganizationWide, IReadOnlySet<Uuid> ProgramIds)
{
    public bool HasAnyAccess => OrganizationWide || ProgramIds.Count > 0;
}

public interface IAccessGrantProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}

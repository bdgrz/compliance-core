using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Readers;

/// <summary>Reads the materialized team-member directory for one team.</summary>
public interface ITeamMemberDirectoryReader
{
    /// <summary>Lists one team's members by member ID.</summary>
    /// <param name="search">A member-ID prefix filter, or <see langword="null"/> for none.</param>
    ValueTask<Page<TeamMemberView>> ListAsync(
        Uuid tenantId,
        Uuid teamId,
        int? limit,
        string? cursor,
        string? search,
        bool descending,
        CancellationToken ct = default);

    /// <summary>Checks event history after this directory's checkpoint for a removal not yet projected.</summary>
    ValueTask<bool> HasPendingRemovalAsync(Uuid tenantId, Uuid teamId, Uuid memberId,
        CancellationToken ct = default) => ValueTask.FromResult(false);

    /// <summary>Returns every current team assignment for one member, including unprojected events.</summary>
    ValueTask<IReadOnlyList<TeamMemberView>> ListMemberAssignmentsAsync(Uuid tenantId,
        Uuid memberId, CancellationToken ct = default) =>
        ValueTask.FromResult<IReadOnlyList<TeamMemberView>>([]);
}

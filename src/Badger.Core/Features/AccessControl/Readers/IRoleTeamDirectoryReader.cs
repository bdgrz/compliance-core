using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Readers;

/// <summary>Reads the materialized role-team directory for one role.</summary>
public interface IRoleTeamDirectoryReader
{
    /// <summary>Lists the teams holding one role.</summary>
    /// <param name="search">A team-ID substring filter, or <see langword="null"/> for none.</param>
    ValueTask<Page<RoleTeamView>> ListAsync(
        Uuid tenantId,
        Uuid roleId,
        int? limit,
        string? cursor,
        string? search,
        bool descending,
        CancellationToken ct = default);
}

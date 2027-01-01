using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     Normalizes the raw <c>Search</c>/<c>Sort</c> members shared by every list request. Each
///     directory has exactly one sortable index today, so <c>Sort</c> only ever toggles direction.
/// </summary>
static class ListRequestNormalization
{
    public static string? NormalizeSearch(string? search) =>
        string.IsNullOrWhiteSpace(search) ? null : search.Trim();

    public static bool IsDescending(string? sort) =>
        sort is not null && sort.Contains("desc", StringComparison.OrdinalIgnoreCase);
}

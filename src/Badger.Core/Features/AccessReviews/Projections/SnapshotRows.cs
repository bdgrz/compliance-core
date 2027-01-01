using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.Snapshots.Models;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Projections;

/// <summary>Builds and orders population rows for the access-review snapshot kinds.</summary>
static class SnapshotRows
{
    public static PopulationRow Row<T>(string key, T value, JsonTypeInfo<T> type) =>
        new(key, JsonSerializer.SerializeToElement(value, type));

    public static void Sort(List<PopulationRow> rows) =>
        rows.Sort(static (left, right) => SnapshotContentIdentity.CompareCodePoints(
            SnapshotContentIdentity.NormalizeText(left.Key),
            SnapshotContentIdentity.NormalizeText(right.Key)));
}

using System.Text.Json;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.Programs.Readers;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Examinations.History;

sealed record RiskSourceEvent(string Area, Uuid AggregateId, Uuid EventId,
    ulong AggregateVersion, DateTimeOffset RecordedAt, string Kind, JsonElement Content)
{
    // Physical source publication retains these bytes without changing the historical logical digest preimage.
    [JsonIgnore]
    public IReadOnlyList<SnapshotSourceContentBlob>? ContentBlobs { get; init; }
}

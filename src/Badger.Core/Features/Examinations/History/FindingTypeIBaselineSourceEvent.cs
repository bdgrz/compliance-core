using System.Text.Json;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.Remediation.Models;
using Badger.Features.Snapshots.Projections;
namespace Badger.Features.Examinations.History;

sealed record FindingTypeIBaselineSourceEvent(
    Uuid EventId,
    ulong ProgramStreamVersion,
    long FindingRevision,
    DateTimeOffset OccurredOn,
    string Kind,
    JsonElement Payload)
{
    [JsonIgnore]
    public IReadOnlyList<SnapshotSourceContentBlob>? ContentBlobs { get; init; }
}

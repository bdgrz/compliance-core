using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Examinations.Models;

/// <summary>Identifies one exact immutable source used by a Type I baseline.</summary>
public sealed record TypeIBaselineSourceReference(
    string Kind,
    Uuid RecordId,
    Uuid VersionId,
    long Revision,
    string ContentSha256,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SnapshotSourceBlob? Content = null);

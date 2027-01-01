using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Examinations.Models;
namespace Badger.Features.Snapshots.Models;

/// <summary>Complete source-body publication proof, stored outside the bounded baseline fact and sealed by its digest.</summary>
public sealed record SnapshotSourcePublicationManifest(Uuid TenantId, Uuid ProgramId, Uuid ExaminationId,
    IReadOnlyList<SnapshotSourcePublicationEntry> Sources)
{
    public const string Schema = "snapshot-source-publication-manifest.v1";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? RecordedThrough { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Uuid? ClosePeriodId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Uuid? CloseOperationId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TypeIBaselineSourceCoverage>? SourceCoverage { get; init; }
}

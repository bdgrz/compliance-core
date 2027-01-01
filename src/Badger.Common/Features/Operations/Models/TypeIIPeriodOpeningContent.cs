using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Immutable opening evidence and exact plan-gap acknowledgements for one Type II period.</summary>
public sealed record TypeIIPeriodOpeningContent(
    Uuid ExaminationId,
    Uuid OpeningSnapshotId,
    string OpeningSnapshotSha256,
    IReadOnlyList<ExaminationContentReference> SourceReferences,
    IReadOnlyList<Uuid> AcknowledgedOpeningGapIds)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableContentRef? SourceContentManifest { get; init; }
}

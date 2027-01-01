using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Operations.Models;

/// <summary>One Type II period stream owns the approved-plan binding, close decision, and immutable snapshots.</summary>
public sealed record TypeIIPeriodView(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid PeriodId,
    string Status,
    long Revision,
    Uuid ExaminationId,
    Uuid TypeIIPlanId,
    int TypeIIPlanVersion,
    string TypeIIPlanContentSha256,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Uuid OpeningSnapshotId,
    string OpeningSnapshotSha256,
    IReadOnlyList<ExaminationContentReference> OpeningSourceReferences,
    IReadOnlyList<Uuid> AcknowledgedOpeningGapIds,
    IReadOnlyList<TypeIIPeriodOccurrenceView> ExpectedOccurrences,
    IReadOnlyList<TypeIIPeriodAmendmentView> Amendments,
    TypeIIPeriodCloseValidationView? CloseValidation,
    IReadOnlyList<TypeIIPeriodCloseApprovalView> CloseApprovals,
    IReadOnlyList<TypeIIPeriodCloseSnapshotView> CloseSnapshots,
    Uuid ActorMemberId,
    string ActorDisplay,
    DateTimeOffset UpdatedAt)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableContentRef? OpeningSourceContentManifest { get; init; }
}

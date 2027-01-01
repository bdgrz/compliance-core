using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Complete sealed impact discovery at one close-amendment receipt cut, including exact native source proofs.</summary>
public sealed record TypeIIPeriodCloseMaterialProof(DurableIntentHeader Header, Uuid PeriodId,
    Uuid SupersededCloseSnapshotId, string SupersededCloseSha256, ImmutableContentRef SourcePublication,
    IReadOnlyList<Uuid> ChangedRecordIds, IReadOnlyList<Uuid> AffectedExaminationMaterialIds,
    IReadOnlyList<TypeIIPeriodCloseNativeSource> SourceFacts)
{
    public const string Schema = "type-ii-period-close-material-proof.v1";
}

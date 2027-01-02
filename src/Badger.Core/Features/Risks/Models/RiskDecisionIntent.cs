using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Models;

/// <summary>
///     The frozen residual assessment or acceptance a pending risk decision will record: exactly one of
///     <paramref name="Assessment" /> and <paramref name="Acceptance" />, computed by the evaluation rules at admission.
///     <paramref name="RequiredSourceUses" /> names the exact facts their owners must hold first, and
///     <paramref name="ControlId" /> the control whose accepted treatment is one of them.
/// </summary>
public sealed record RiskDecisionIntent(DurableIntentHeader Header, Uuid ProgramId, Uuid RiskId, Uuid? ControlId,
    RiskAssessmentRecordedBody? Assessment, RiskAcceptedBody? Acceptance,
    ImmutableSelectionManifest RequiredSourceUses)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "risk-decision-intent.v1";

    /// <summary>The evaluation change to record.</summary>
    public object Mutation() => Assessment is null ? Acceptance! : Assessment;
}

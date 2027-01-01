using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Risks.Models;

/// <summary>One attributable, immutable change to a risk's evaluation.</summary>
public sealed record RiskEvaluationHistoryEntryView(Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long Revision, string Kind, RiskAssessmentView? Assessment, RiskTreatmentView? Treatment,
    RiskAcceptanceView? Acceptance, ActorReference Actor, DateTimeOffset OccurredAt);

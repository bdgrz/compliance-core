using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Risks.Models;
/// <summary>Three current assessment slots and the current decisions, stored as immutable content.</summary>
public sealed record RiskEvaluationCurrentAuthority(RiskAssessmentView? Inherent, RiskAssessmentView? Target,
    RiskAssessmentView? Residual, RiskTreatmentView? Treatment, RiskAcceptanceView? LatestAcceptance,
    ActorReference? LastChangedBy, DateTimeOffset? LastChangedAt);

using Cntryl.Portia;
using Badger.Features.Risks.Rules;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Projections;

public sealed record RiskEvaluationReadSnapshot(RiskEvaluation Owner, RiskEvaluationRules Rules, IReadOnlyList<DomainEvent> Facts)
{
    public Uuid Id => Owner.Id;
    public Uuid TenantId => Owner.TenantId;
    public Uuid ProgramId => Owner.ProgramId;
    public long Revision => Owner.Revision;
    public EventStreamAddress Stream => Owner.Stream;
    public RiskTreatmentView? Treatment => Rules.Treatment;
    public RiskEvaluationView ToView() => Rules.ToView();
    public RiskAssessmentView? Latest(string phase) => Rules.Latest(phase);
    public RiskAssessmentView? FindAssessment(Uuid id) => Rules.FindAssessment(id);
    public RiskAcceptanceView? FindAcceptance(Uuid id) => Rules.FindAcceptance(id);
    public RiskAccepted? AcceptanceFact(Uuid id) => Facts.OfType<RiskAccepted>().SingleOrDefault(value => value.Operation.RootOperationId == id);
}

using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;
/// <summary>Exercises the transient business rules over actual structured mutation bodies.</summary>
sealed class RiskEvaluationRulesScenario(RiskEvaluationRules rules)
{
    public RiskEvaluationRules Aggregate => rules;
    public IReadOnlyList<object> PendingEvents => rules.PendingChanges;
    public RiskEvaluationRulesScenario Given(params object[] facts)
    {
        foreach (var fact in facts)
            rules.Apply(fact);
        rules.ClearPendingChanges();
        return this;
    }
}

using Badger.Features.AccessControl.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>A stable Compliance policy outcome for independence checks.</summary>
public enum IndependenceDecisionCode
{
    Allowed,
    PersonPracticeConflict,
    AssignmentInvalid,
    EvaluationInputInvalid,
    ServiceHistoryInvalid,
    RecentImpairingService,
    PartnerEvaluationRequired,
    RuleSetInvalid,
    ServiceNotClassified,
}

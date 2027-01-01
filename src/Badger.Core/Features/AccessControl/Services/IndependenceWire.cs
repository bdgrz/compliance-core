using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessControl.Services;

/// <summary>Maps authored wire strings of the independence rules to policy values and policy decisions back to wire codes.</summary>
static class IndependenceWire
{
    public static IndependenceServiceClassification Classification(string value) => value switch
    {
        "compatible" => IndependenceServiceClassification.Compatible,
        "conditionally_compatible" => IndependenceServiceClassification.ConditionallyCompatible,
        "impairing" => IndependenceServiceClassification.Impairing,
        _ => throw new InvalidOperationException("An authored classification was invalid."),
    };

    public static string Code(IndependenceDecisionCode code) => code switch
    {
        IndependenceDecisionCode.Allowed => "allowed",
        IndependenceDecisionCode.RecentImpairingService => "recent_impairing_service",
        IndependenceDecisionCode.PartnerEvaluationRequired => "partner_evaluation_required",
        IndependenceDecisionCode.ServiceNotClassified => "service_not_classified",
        _ => throw new InvalidOperationException("An invalid policy result cannot be retained as an evaluation."),
    };
}

using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Services;

/// <summary>The source families required for a complete Type I point-in-time baseline.</summary>
public static class TypeIBaselineSourceFamilies
{
    public static IReadOnlyList<string> Required { get; } = Array.AsReadOnly(new[]
    {
        "approved_boundary",
        "workforce",
        "applications",
        "reviewed_systems",
        "system_components",
        "information_assets",
        "data_flows",
        "commitments",
        "system_requirements",
        "criteria",
        "controls",
        "control_criterion_mappings",
        "control_evaluations",
        "policies",
        "policy_communications",
        "access_expectations",
        "access_review_campaigns",
        "risks",
        "providers",
        "evidence_governance",
        "findings",
    });
}

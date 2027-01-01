using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Commands;
namespace Badger.Features.Remediation.Services;

/// <summary>The status vocabulary of findings and corrective actions, and the materiality mapping of severities.</summary>
public static class FindingStates
{
    public const string Open = "open";
    public const string Closing = "closing";
    public const string Remediated = "remediated";
    public const string Closed = "closed";
    public const string Accepted = "accepted";
    public const string Overdue = "overdue";
    public const string Unresolved = "unresolved";
    public const string Completed = "completed";
    public const string Cancelled = "cancelled";
    public const string RiskAcceptance = "risk_acceptance";
    public const string Waiver = "waiver";

    /// <summary>The work-queue materiality of a finding severity.</summary>
    public static string Materiality(string severity) => severity switch
    {
        "high" => "high",
        "moderate" => "medium",
        _ => "low",
    };
}

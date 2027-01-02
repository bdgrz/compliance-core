using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Processes.Models;
namespace Badger.Features.Operations.Services;

/// <summary>The wire state names of operating plan versions and control occurrences.</summary>
public static class ControlOperationStates
{
    public const string PendingApproval = "pending_approval";
    public const string Approved = "approved";
    public const string Superseded = "superseded";
    public const string Replaced = "replaced";
    public const string Expected = "expected";
    public const string Missed = "missed";
    public const string Open = "open";
    public const string Submitted = "submitted";
    public const string Returned = "returned";
    public const string ActionRequested = "action_requested";
    public const string Deferred = "deferred";
    public const string Complete = "complete";
    public const string Failed = "failed";
    public const string NotApplicable = "not_applicable";
    public const string Skipped = "skipped";
}

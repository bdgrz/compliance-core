using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Risks.Services;

/// <summary>The outcome, trigger and action status vocabulary shared by the risk governance owners and their readers.</summary>
public static class RiskStates
{
    /// <summary>The outcome that accepts a treatment assertion or an action completion.</summary>
    public const string Accept = "accept";

    /// <summary>The outcome that rejects a treatment assertion or an action completion.</summary>
    public const string Reject = "reject";

    /// <summary>The trigger kind raised when a later risk method version is published.</summary>
    public const string MethodChanged = "method_changed";

    /// <summary>The trigger kind raised when a successor boundary version is approved.</summary>
    public const string BoundaryChanged = "boundary_changed";

    /// <summary>The status of a treatment action with open work.</summary>
    public const string ActionOpen = "open";

    /// <summary>The status of a treatment action whose completion awaits independent review.</summary>
    public const string ActionSubmitted = "completion_submitted";

    /// <summary>The status of a treatment action whose completion was independently accepted.</summary>
    public const string ActionCompleted = "completed";

    /// <summary>The status of a canceled treatment action.</summary>
    public const string ActionCancelled = "cancelled";

    /// <summary>The status of a proposed control treatment assertion.</summary>
    public const string TreatmentProposed = "proposed";

    /// <summary>The status of an accepted control treatment assertion.</summary>
    public const string TreatmentAccepted = "accepted";

    /// <summary>The status of a rejected control treatment assertion.</summary>
    public const string TreatmentRejected = "rejected";

    /// <summary>The status of an accepted assertion replaced by a newer accepted version of the same control.</summary>
    public const string TreatmentSuperseded = "superseded";

    /// <summary>The status of a retired control treatment assertion.</summary>
    public const string TreatmentRetired = "retired";
}

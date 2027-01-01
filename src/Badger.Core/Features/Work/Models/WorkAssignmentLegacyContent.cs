using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Models;

/// <summary>Complete imported per-item legacy chronology with its exact read-only source cut.</summary>
public sealed record WorkAssignmentLegacyContent(WorkAssignmentState State, WorkAssignmentLegacyProof Proof)
{
    public const string Schema = "work-assignment-legacy-history.v2";
}

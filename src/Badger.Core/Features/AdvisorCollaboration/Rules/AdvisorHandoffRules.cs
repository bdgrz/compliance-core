using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Rules;

/// <summary>Request-level validation shared by the handoff and feedback commands.</summary>
static class AdvisorHandoffRules
{
    public static readonly IReadOnlySet<string> FeedbackKinds = new HashSet<string>(StringComparer.Ordinal)
        { "comment", "change_request", "validated" };

    public static bool ValidSelection(IReadOnlyList<AdvisorRecordVersion>? selection) =>
        selection is { Count: > 0 and <= AdvisorHandoff.MaximumSelectionCount } &&
        selection.All(static item => item is not null && item.HasValidIdentity) &&
        selection.Select(static item => (item.SourceFamily, item.RecordId, item.EntryId))
            .Distinct().Count() == selection.Count;

    public static bool ValidActor(ActorReference? actor) => actor is not null &&
        !string.IsNullOrWhiteSpace(actor.Kind) && !string.IsNullOrWhiteSpace(actor.Id) &&
        !string.IsNullOrWhiteSpace(actor.Display);

    public static Result Invalid(string message) =>
        Result.Failure(new RequestError(RequestErrorKind.Validation, message));

    public static Result NotFound() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The advisor handoff was not found in the requested program."));

    public static Result Forbidden(string message) =>
        Result.Failure(new RequestError(RequestErrorKind.Forbidden, message));

    /// <summary>The handoff snapshot is created and belongs to the requested program.</summary>
    public static bool InProgram(AdvisorHandoff handoff, Uuid programId) =>
        handoff.IsCreated && handoff.ProgramId == programId;
}

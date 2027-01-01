using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Workforce.Events;
namespace Badger.Features.Workforce.Aggregates;

/// <summary>
///     Owns the attributed closure of one workforce observation, keyed by the observation ID. A
///     closure is final: when the underlying facts change, a new observation is issued instead.
/// </summary>
public sealed class WorkforceObservationResolution : Aggregate
{
    static readonly string[] Outcomes = ["resolved", "dismissed"];

    readonly Uuid _tenantId;
    string? _resolution;
    string? _note;

    public bool IsResolved => _resolution is not null;

    public WorkforceObservationResolution(Uuid tenantId, Uuid observationId)
        : base(observationId, new EventStreamAddress(tenantId.ToString(),
            "workforce-observation-resolutions", observationId.ToString()))
    {
        _tenantId = tenantId;
        On<WorkforceObservationResolved>(ev =>
        {
            _resolution = ev.Resolution;
            _note = ev.Note;
        });
    }

    public CommandFailure? Resolve(string resolution, string note, ActorReference actor,
        DateTimeOffset resolvedAt)
    {
        if (!Outcomes.Contains(resolution))
            return CommandFailure.InvalidContent("The resolution must be resolved or dismissed.");
        var clean = note?.Trim() ?? string.Empty;
        if (clean.Length is 0 or > 1000)
            return CommandFailure.InvalidContent(
                "A resolution requires a note of 1 to 1000 characters.");
        if (_resolution is not null)
            return _resolution == resolution && _note == clean
                ? null
                : CommandFailure.StateConflict("The workforce observation is already closed.");
        RaiseEvent(new WorkforceObservationResolved(_tenantId, Id, resolution, clean, actor,
            resolvedAt));
        return null;
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Risks.Models;

/// <summary>
///     A durable M0-D10 reassessment trigger. <c>TriggerKind</c> is <c>method_changed</c> or
///     <c>boundary_changed</c>; <c>SourceReference</c> names the exact changed record. Status is
///     evaluated when read: open until a residual assessment is recorded after
///     <c>RaisedAt</c>, then resolved.
/// </summary>
public sealed record RiskReassessmentTriggerView(Uuid TriggerId, Uuid RiskId,
    string TriggerKind, string SourceReference, DateTimeOffset RaisedAt,
    string Status = "open");

using Cntryl.Portia;
namespace Badger.Features.Incidents.Models;

/// <summary>An immutable incident content version and its recorder attribution.</summary>
public sealed record ComplianceIncidentVersionView(
    int Version,
    ComplianceIncidentContent Content,
    string ContentSha256,
    Uuid RecordedByMemberId,
    string RecordedByDisplay,
    DateTimeOffset RecordedAt,
    string ChangeReason);

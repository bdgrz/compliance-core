using Cntryl.Portia;
namespace Badger.Features.Incidents.Models;

/// <summary>Incidents within authorized program/period scope.</summary>
public sealed record ComplianceIncidentSummaryView(Uuid TenantId, Uuid ProgramId, Uuid ComplianceIncidentId, string Name, string Status, DateTimeOffset UpdatedAt);

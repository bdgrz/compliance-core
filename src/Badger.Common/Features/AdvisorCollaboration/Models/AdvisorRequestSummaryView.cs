using Cntryl.Portia;
namespace Badger.Features.AdvisorCollaboration.Models;

/// <summary>Scoped handoff directory with status and review readiness.</summary>
public sealed record AdvisorRequestSummaryView(Uuid TenantId, Uuid ProgramId, Uuid AdvisorRequestId,
    string Name, string Status, DateTimeOffset UpdatedAt, Uuid? ComparedToHandoffId = null);

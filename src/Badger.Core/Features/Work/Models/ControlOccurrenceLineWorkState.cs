using Cntryl.Portia;
namespace Badger.Features.Work.Models;

public sealed record ControlOccurrenceLineWorkState(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    long PlanRevision, Uuid? CurrentPlanVersionId, Uuid? PendingPlanVersionId);

using Cntryl.Portia;
namespace Badger.Features.Work.Models;

public sealed record ControlOperatingPlanLineWorkState(Uuid TenantId, Uuid ProgramId,
    Uuid ControlId, long Revision, Uuid? PendingPlanVersionId);

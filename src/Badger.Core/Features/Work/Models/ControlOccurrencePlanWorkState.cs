using Cntryl.Portia;
using Badger.Features.Operations.Models;
namespace Badger.Features.Work.Models;

public sealed record ControlOccurrencePlanWorkState(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid PlanVersionId, Uuid ControlVersionId, long Revision, string Status,
    OperatingHolder Owner, OperatingHolder? BackupOwner, Uuid ReviewerMemberId,
    ControlCadence Cadence, DateOnly EffectiveFrom, DateOnly? EffectiveUntil);

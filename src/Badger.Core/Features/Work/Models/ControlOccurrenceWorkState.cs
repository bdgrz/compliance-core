using Cntryl.Portia;
using Badger.Features.Operations.Models;
namespace Badger.Features.Work.Models;

public sealed record ControlOccurrenceWorkState(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid OccurrenceId, long Revision, string Kind, Uuid ControlVersionId, Uuid PlanVersionId,
    DateOnly? PeriodStart, DateOnly? PeriodEnd, DateOnly? DueOn, OperatingHolder Assignee,
    string State, ControlOccurrenceAttestationWorkState? LatestAttestation);

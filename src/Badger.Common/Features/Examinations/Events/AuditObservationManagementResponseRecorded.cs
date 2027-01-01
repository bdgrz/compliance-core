using Cntryl.Portia;
using Badger.Features.Examinations.Models;
namespace Badger.Features.Examinations.Events;

/// <summary>Retains management's response separately from the externally authored wording.</summary>
[Discriminator("bdgrz.examinations.audit-observation-management-response-recorded", 1)]
public sealed record AuditObservationManagementResponseRecorded(Uuid TenantId, Uuid SubjectId,
    long Revision, Uuid? ActorMemberId, Uuid ProgramId,
    AuditObservationManagementResponseView Response, DateTimeOffset OccurredAt) : DomainEvent;

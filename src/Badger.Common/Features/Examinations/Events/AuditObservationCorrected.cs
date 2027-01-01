using Cntryl.Portia;
using Badger.Features.Examinations.Models;
namespace Badger.Features.Examinations.Events;

/// <summary>Retains a received auditor correction while preserving its predecessor in source history.</summary>
[Discriminator("bdgrz.examinations.audit-observation-corrected", 1)]
public sealed record AuditObservationCorrected(Uuid TenantId, Uuid SubjectId, long Revision,
    Uuid? ActorMemberId, Uuid ProgramId, int PreviousSourceVersion,
    AuditObservationReceivedVersion Received, string Reason, DateTimeOffset OccurredAt) : DomainEvent;

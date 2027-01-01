using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Contracts;

namespace Badger.Features.Examinations.Events;

/// <summary>The committed dates confirmed examination decision.</summary>
[Discriminator("bdgrz.examinations.examination-dates-confirmed", 1)]
public sealed record ExaminationDatesConfirmed(Uuid TenantId, Uuid SubjectId, Uuid CommandId,
    long OriginalExpectedRevision, string AuthoredIntentSha256, Uuid ActorMemberId,
    string ActorDisplay, DateTimeOffset OccurredAt, ExaminationView State)
    : DomainEvent, IExaminationSetupFact;

using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Contracts;

namespace Badger.Features.Examinations.Events;

/// <summary>The committed signers named examination decision.</summary>
[Discriminator("bdgrz.examinations.examination-signers-named", 1)]
public sealed record ExaminationSignersNamed(Uuid TenantId, Uuid SubjectId, Uuid CommandId,
    long OriginalExpectedRevision, string AuthoredIntentSha256, Uuid ActorMemberId,
    string ActorDisplay, DateTimeOffset OccurredAt, ExaminationView State)
    : DomainEvent, IExaminationSetupFact;

using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Events;

/// <summary>Retains one named executive's exact signed representation-letter artifact.</summary>
[Discriminator("bdgrz.examinations.management-representation-letter-signed", 1)]
public sealed record ManagementRepresentationLetterSigned(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    ManagementRepresentationLetterView State,
    DateTimeOffset OccurredAt) : DomainEvent;

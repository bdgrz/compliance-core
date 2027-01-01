using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Models;
namespace Badger.Features.Examinations.Events;

/// <summary>Appends a revised immutable Type II plan after a review requests changes.</summary>
[Discriminator("bdgrz.examinations.type-i-i-plan-revised", 1)]
public sealed record TypeIIPlanRevised(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    TypeIIPlanView State,
    DateTimeOffset OccurredAt) : DomainEvent;

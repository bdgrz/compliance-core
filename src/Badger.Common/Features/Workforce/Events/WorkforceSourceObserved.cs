using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.source.observed", 1)]
public sealed record WorkforceSourceObserved(Uuid TenantId, Uuid ObservationId,
    WorkforceSourceIdentity Source, string TargetKind, Uuid TargetId, long ObservedTargetRevision,
    WorkforceSourceFacts Facts, DateTimeOffset ObservedAt, ActorReference Actor,
    DateTimeOffset RecordedAt) : DomainEvent;

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.observation.resolved", 1)]
public sealed record WorkforceObservationResolved(Uuid TenantId, Uuid ObservationId,
    string Resolution, string Note, ActorReference Actor, DateTimeOffset ResolvedAt) : DomainEvent;

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.independence.service-reevaluated", 1)]
public sealed record ServiceIndependenceReevaluated(Uuid TenantId, long ExpectedSequence,
    ServiceIndependenceReevaluationView Reevaluation) : DomainEvent;

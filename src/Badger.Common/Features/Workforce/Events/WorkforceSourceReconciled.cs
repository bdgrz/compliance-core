using Cntryl.Portia;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.source.reconciled", 1)]
public sealed record WorkforceSourceReconciled(Uuid TenantId, Uuid ObservationId, long Revision,
    WorkforceSourceDecision Decision) : DomainEvent;

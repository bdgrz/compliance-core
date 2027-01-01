using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.independence.assignment-reevaluated", 1)]
public sealed record AssignmentIndependenceReevaluated(Uuid TenantId, long ExpectedSequence,
    AssignmentIndependenceReevaluationView Reevaluation) : DomainEvent;

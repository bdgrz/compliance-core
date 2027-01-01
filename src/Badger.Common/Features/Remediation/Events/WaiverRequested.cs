using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Events;

[Discriminator("bdgrz.waiver.requested", 1)]
public sealed record WaiverRequested(Uuid TenantId, Uuid WaiverId, string Rule,
    IReadOnlyList<WaiverScopeRecord> Scope, string Rationale, string CompensatingAction,
    DateTimeOffset ExpiresAt, ActorReference RequestedBy, DateTimeOffset RequestedAt) : DomainEvent;

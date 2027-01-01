using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;

namespace Badger.Features.Risks.Events;

[Discriminator("bdgrz.risk.program_trigger.raised", 1)]
public sealed record RiskReassessmentTriggerRaised(Uuid TenantId, Uuid ProgramId, Uuid TriggerId,
    Uuid CommandId, string Kind, string Summary, SourceFactLocator? Source, string AuthoredIntentSha256,
    ActorReference RaisedBy, DateTimeOffset RaisedAt) : DomainEvent;

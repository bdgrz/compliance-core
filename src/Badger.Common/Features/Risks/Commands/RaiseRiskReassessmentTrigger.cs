using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Proofs.Models;

namespace Badger.Features.Risks.Commands;

[Discriminator("bdgrz.risk.program_trigger.raise", 1)]
public sealed record RaiseRiskReassessmentTrigger(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    Uuid TriggerId, string Kind, string Summary, SourceFactLocator? Source)
    : IRequest, ICallable;

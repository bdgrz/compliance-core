using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;

namespace Badger.Features.Risks.Commands;

[Discriminator("bdgrz.risk.program_trigger.triage", 1)]
public sealed record TriageRiskReassessmentTrigger(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    Uuid TriggerId, long ExpectedRevision, IReadOnlyList<Uuid> AffectedRiskIds, string? ReasonWhenNone)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;

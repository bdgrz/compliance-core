using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Operations.Commands;

/// <summary>Proposes a complete Type II plan tied to one examination and exact source versions.</summary>
[Discriminator("bdgrz.operations.propose-type-iioperating-plan", 2)]
public sealed record ProposeTypeIIOperatingPlan(Uuid TenantId, Uuid ProgramId, Uuid PlanId,
    Uuid ExaminationId, TypeIIPlanContent Content)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.programs.get-next-period-plan", 1)]
public sealed record GetNextPeriodPlan(Uuid TenantId, Uuid ProgramId, Uuid NextPeriodPlanId)
    : IRequest<NextPeriodPlanView>, IProgramReadRequest, ICallable;

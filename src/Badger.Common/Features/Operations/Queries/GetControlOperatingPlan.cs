using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Queries;

[Discriminator("bdgrz.control.operating_plan.get", 1)]
public sealed record GetControlOperatingPlan(Uuid TenantId, Uuid ProgramId, Uuid ControlId)
    : IReadOnlyRequest, IRequest<ControlOperatingPlanSetView>, IProgramReadRequest, ICallable;

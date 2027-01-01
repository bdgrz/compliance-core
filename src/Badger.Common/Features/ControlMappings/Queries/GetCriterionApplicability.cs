using Cntryl.Portia;
using Badger.Features.ControlMappings.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.ControlMappings.Queries;

[Discriminator("bdgrz.criterion_applicability.get", 1)]
public sealed record GetCriterionApplicability(Uuid TenantId, Uuid ProgramId, Uuid DecisionId)
    : IReadOnlyRequest, IRequest<CriterionApplicabilityView>, IProgramReadRequest, ICallable;

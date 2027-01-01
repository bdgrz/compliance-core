using Cntryl.Portia;
using Badger.Features.ControlMappings.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.ControlMappings.Queries;

[Discriminator("bdgrz.control_mapping.get", 1)]
public sealed record GetControlCriterionMapping(Uuid TenantId, Uuid ProgramId, Uuid MappingId)
    : IReadOnlyRequest, IRequest<ControlCriterionMappingView>, IProgramReadRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.PolicyDistribution.Queries;

/// <summary>Reads the latest version, or the exact <c>Version</c> when given.</summary>
[Discriminator("bdgrz.training_requirement.get", 1)]
public sealed record GetTrainingRequirement(Uuid TenantId, Uuid ProgramId,
    Uuid RequirementId, long? Version = null)
    : IReadOnlyRequest, IRequest<TrainingRequirementView>, IProgramReadRequest, ICallable;

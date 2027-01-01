using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.PolicyDistribution.Queries;

[Discriminator("bdgrz.training_requirements.list", 1)]
public sealed record ListTrainingRequirements(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<TrainingRequirementView>>, IProgramReadRequest, ICallable;

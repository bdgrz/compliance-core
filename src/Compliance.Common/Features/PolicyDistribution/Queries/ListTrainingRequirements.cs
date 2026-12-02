using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.PolicyDistribution.Models;
using Bdgrz.Compliance.Features.Programs.Contracts;
namespace Bdgrz.Compliance.Features.PolicyDistribution.Queries;

[Discriminator("bdgrz.training_requirements.list", 1)]
public sealed record ListTrainingRequirements(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<TrainingRequirementView>>, IProgramReadRequest, ICallable;

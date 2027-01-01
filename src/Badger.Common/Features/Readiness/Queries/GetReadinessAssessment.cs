using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Readiness.Queries;

[Discriminator("bdgrz.readiness.assessment.get", 1)]
public sealed record GetReadinessAssessment(Uuid TenantId, Uuid ProgramId, Uuid AssessmentId)
    : IReadOnlyRequest, IRequest<ReadinessAssessmentView>, IProgramReadRequest, ICallable;

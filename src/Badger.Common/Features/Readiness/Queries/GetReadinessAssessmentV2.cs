using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
using Cntryl.Portia;

namespace Badger.Features.Readiness.Queries;

[Discriminator("bdgrz.readiness.assessment.get", 2)]
public sealed record GetReadinessAssessmentV2(Uuid TenantId, Uuid ProgramId, Uuid AssessmentId)
    : IRequest<ReadinessAssessmentResult>, IProgramReadRequest, ICallable;

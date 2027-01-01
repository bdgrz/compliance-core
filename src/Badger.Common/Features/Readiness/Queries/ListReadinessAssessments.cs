using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Readiness.Queries;

[Discriminator("bdgrz.readiness.assessments.list", 1)]
public sealed record ListReadinessAssessments(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ReadinessAssessmentSummaryView>>, IProgramReadRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.examinations.get-examination-engagement", 1)]
public sealed record GetExaminationEngagement(Uuid TenantId, Uuid ProgramId, Uuid ExaminationEngagementId)
    : IReadOnlyRequest, IRequest<ExaminationEngagementView>, IProgramReadRequest, ICallable;

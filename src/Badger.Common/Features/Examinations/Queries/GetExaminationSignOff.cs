using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.examinations.get-examination-sign-off", 1)]
public sealed record GetExaminationSignOff(Uuid TenantId, Uuid ProgramId, Uuid ExaminationSignOffId)
    : IRequest<ExaminationSignOffView>, IProgramReadRequest, ICallable;

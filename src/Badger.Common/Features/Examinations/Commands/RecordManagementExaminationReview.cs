using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Commands;

/// <summary>Records management's review of one exact examination source chain.</summary>
[Discriminator("bdgrz.examinations.record-management-examination-review", 2)]
public sealed record RecordManagementExaminationReview(Uuid TenantId, Uuid ProgramId,
    Uuid ExaminationId, Uuid SignOffId, ExaminationSignOffContent Content)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;

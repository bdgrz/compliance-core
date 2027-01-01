using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Examinations.Models;

namespace Badger.Features.Examinations.Commands;

/// <summary>Records the named open examination decision for one examination.</summary>
[Discriminator("bdgrz.examinations.open-examination", 1)]
public sealed record OpenExamination(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ExaminationId,
    string ExaminationType, ExaminationAuditor Auditor)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable
{
    string IProgramScopedRequest.RequiredPermission => "examinations.manage";
}

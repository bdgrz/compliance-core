using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Examinations.Models;

namespace Badger.Features.Examinations.Commands;

/// <summary>Records the named change examination auditor decision for one examination.</summary>
[Discriminator("bdgrz.examinations.change-examination-auditor", 1)]
public sealed record ChangeExaminationAuditor(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ExaminationId,
    long ExpectedRevision, ExaminationAuditor Auditor)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable
{
    string IProgramScopedRequest.RequiredPermission => "examinations.manage";
}

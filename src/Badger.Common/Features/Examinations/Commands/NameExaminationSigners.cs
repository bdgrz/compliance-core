using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Examinations.Models;

namespace Badger.Features.Examinations.Commands;

/// <summary>Records the named name examination signers decision for one examination.</summary>
[Discriminator("bdgrz.examinations.name-examination-signers", 1)]
public sealed record NameExaminationSigners(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ExaminationId,
    long ExpectedRevision, Uuid CeoSignerMemberId, Uuid CisoSignerMemberId)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable
{
    string IProgramScopedRequest.RequiredPermission => "tenant.rbac.manage";
}

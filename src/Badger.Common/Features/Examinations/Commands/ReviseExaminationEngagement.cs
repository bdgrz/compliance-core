using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Commands;

/// <summary>Records the revise examination engagement intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.examinations.revise-examination-engagement", 2)]
public sealed record ReviseExaminationEngagement(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ExaminationId, long ExpectedRevision, string AuditFirm, DateOnly PeriodStart, DateOnly? PeriodEnd, IReadOnlyList<string> TrustServicesCategories, IReadOnlyList<Uuid>? ManagementContactMemberIds = null) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

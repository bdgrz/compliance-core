using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Commands;

/// <summary>Records the create examination engagement intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.examinations.create-examination-engagement", 1)]
public sealed record CreateExaminationEngagement(Uuid TenantId, Uuid ProgramId, Uuid ExaminationId, string EngagementType, string AuditFirm, DateOnly PeriodStart, DateOnly? PeriodEnd, IReadOnlyList<string> TrustServicesCategories, Uuid BoundaryId, IReadOnlyList<Uuid>? ManagementContactMemberIds = null) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => ExaminationId;
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Responsibilities.Queries;

[Discriminator("bdgrz.member.responsibilities.list", 1)]
public sealed record ListMemberResponsibilities(Uuid TenantId, Uuid UserId)
    : IReadOnlyRequest, IRequest<IReadOnlyList<ResponsibilityAssignmentView>>, IRbacManagementRequest, ICallable;

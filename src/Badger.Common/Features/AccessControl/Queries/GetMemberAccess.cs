using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.member.access.get", 1)]
public sealed record GetMemberAccess(Uuid TenantId, Uuid UserId,
    string? ExpectedBuiltInRole = null)
    : IReadOnlyRequest, IRequest<MemberAccessView>, IRbacManagementRequest, ICallable;

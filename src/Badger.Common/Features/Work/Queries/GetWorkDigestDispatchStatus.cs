using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Queries;

/// <summary>Reads a member's durable weekly digest delivery status for one tenant-local record.</summary>
[Discriminator("bdgrz.work.digest.dispatch.status.get", 1)]
public sealed record GetWorkDigestDispatchStatus(Uuid TenantId, Uuid MemberId, DateOnly WeekOf)
    : IReadOnlyRequest, IRequest<WorkDigestDispatchStatusView>, ICallable, IPlatformOperatorRequest;

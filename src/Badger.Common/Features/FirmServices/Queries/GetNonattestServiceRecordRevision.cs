using Cntryl.Portia;
using Badger.Features.FirmServices.Models;
namespace Badger.Features.FirmServices.Queries;

/// <summary>Reads one immutable historical service revision while retaining current authorization.</summary>
[Discriminator("bdgrz.firm-services.nonattest.get-revision", 1)]
public sealed record GetNonattestServiceRecordRevision(Uuid TenantId, Uuid RecordId, long Revision)
    : IRequest<NonattestServiceRecordView>, ICallable;

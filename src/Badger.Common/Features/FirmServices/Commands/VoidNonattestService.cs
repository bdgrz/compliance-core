using Cntryl.Portia;
using Badger.Features.FirmServices.Models;
namespace Badger.Features.FirmServices.Commands;

/// <summary>Records one named nonattest service decision.</summary>
[Discriminator("bdgrz.firm-services.nonattest.void", 1)]
public sealed record VoidNonattestService(Uuid CommandId, Uuid TenantId, Uuid RecordId, long ExpectedRevision,
    string Reason) : IRequest<NonattestServiceRecordView>, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

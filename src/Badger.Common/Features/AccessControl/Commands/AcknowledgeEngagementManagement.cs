using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Admits the owning client's personal management acknowledgement against the exact engagement content revision
///     and the exact service epoch, and acknowledges it with a fixed 202. <paramref name="AcknowledgementId" /> is the
///     logical operation identity. The acknowledgement is materialized later, only after the engagement owner
///     authorizes the personal decision; it never approves production acceptance.
/// </summary>
[Discriminator("bdgrz.service-engagement.management-acknowledge", 1)]
public sealed record AcknowledgeEngagementManagement(Uuid TenantId, Uuid EngagementId, Uuid AcknowledgementId,
    long ExpectedEngagementRevision, IReadOnlyList<Uuid> CompleteServiceRecordIds, string Statement,
    long ExpectedServiceEpoch)
    : IRequest<OperationAcceptedResponse>, IIndependenceAdministrationRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => AcknowledgementId;
}

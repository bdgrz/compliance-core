using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Commands;

/// <summary>
///     Answers an open request with a captured evidence artifact; the owner or a program manager may fulfil it.
///     <paramref name="ExpectedRevision" /> is the revision of the evidence request, and HTTP is the only entry point.
/// </summary>
[Discriminator("bdgrz.evidence.request.fulfil", 2)]
public sealed record FulfilEvidenceRequest(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid EvidenceRequestId,
    long ExpectedRevision, Uuid ArtifactId)
    : IRequest<EvidenceRequestView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

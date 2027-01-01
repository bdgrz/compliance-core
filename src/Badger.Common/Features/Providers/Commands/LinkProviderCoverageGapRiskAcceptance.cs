using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Providers.Commands;

/// <summary>
///     Links an existing R1-07 acceptance without resolving or closing the provider gap.
///     <paramref name="CommandId" /> is the logical identity and becomes the id of the immutable link;
///     <paramref name="ExpectedGapRevision" /> is the revision of the gap owner, which serializes the open-gap and
///     duplicate (risk, acceptance) checks at admission.
/// </summary>
[Discriminator("bdgrz.provider.coverage_gap.link_risk_acceptance", 1)]
public sealed record LinkProviderCoverageGapRiskAcceptance(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    Uuid ProviderId, Uuid GapId, long ExpectedGapRevision, Uuid RiskId, Uuid AcceptanceId)
    : IRequest<OperationAcceptedResponse>, IProviderManagementRequest, IClientManagementMutationRequest,
        IProgramScopedRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

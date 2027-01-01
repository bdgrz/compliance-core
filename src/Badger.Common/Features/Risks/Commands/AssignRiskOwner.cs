using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Risks.Commands;

/// <summary>
///     Assigns the governed workforce person accountable for the risk; HTTP-only. <paramref name="ExpectedRevision" />
///     is the revision of the risk's governance owner, which counts owner assignments and reassessment triggers.
/// </summary>
[Discriminator("bdgrz.risk.owner.assign", 2)]
public sealed record AssignRiskOwner(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long ExpectedRevision, Uuid PersonId, string Rationale)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Commands;

/// <summary>
///     Asserts that an exact approved control version treats the risk under <c>mitigate</c>. The assertion counts only
///     after an independent review accepts it. <paramref name="CommandId" /> is the treatment identity and
///     <paramref name="ExpectedRevision" /> the revision of the (risk, control) assertion line, zero for a new line.
///     HTTP-only.
/// </summary>
[Discriminator("bdgrz.risk.control_treatment.propose", 2)]
public sealed record ProposeRiskControlTreatment(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long ExpectedRevision, Uuid ControlId, Uuid ControlVersionId, string Rationale)
    : IRequest<RiskControlTreatmentRegistration>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

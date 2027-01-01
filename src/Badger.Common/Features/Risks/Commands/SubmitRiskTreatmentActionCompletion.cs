using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Commands;

/// <summary>
///     Reports that a treatment action reached its target state, citing at least one fulfilled program evidence
///     request. The action stays incomplete until an independent review accepts the exact submission.
///     <paramref name="CommandId" /> is the submission identity. HTTP-only.
/// </summary>
[Discriminator("bdgrz.risk.treatment_action.completion.submit", 2)]
public sealed record SubmitRiskTreatmentActionCompletion(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    Uuid RiskId, Uuid ActionId, long ExpectedRevision, string Summary,
    IReadOnlyList<Uuid> EvidenceRequestIds)
    : IRequest<RiskTreatmentActionCompletionRegistration>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

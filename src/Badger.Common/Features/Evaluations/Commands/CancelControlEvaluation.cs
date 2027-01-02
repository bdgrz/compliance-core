using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evaluations.Models;
using Badger.Features.Operations.Contracts;
namespace Badger.Features.Evaluations.Commands;

/// <summary>
///     Ends an evaluation that will not be completed, by its evaluator or a program manager. Recorded steps,
///     submissions and reviews stay in history and an accepted evaluation cannot be cancelled. Cancelling a retest
///     frees its predecessor for the next one. <paramref name="CommandId" /> is the logical operation identity and
///     <paramref name="ExpectedRevision" /> the revision of this evaluation.
/// </summary>
[Discriminator("bdgrz.control.evaluation.cancel", 1)]
public sealed record CancelControlEvaluation(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid EvaluationId, long ExpectedRevision, string Rationale)
    : IRequest<ControlEvaluationView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest,
        ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

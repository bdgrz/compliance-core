using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evaluations.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.Evaluations.Commands;

/// <summary>
///     Starts an evaluation against one exact immutable control-evaluation plan version.
///     <paramref name="EvaluationId" /> is the identity of the new evaluation and the logical operation identity, so an
///     exact retry returns the original view. A retest names the accepted evaluation it retests and may use that
///     evaluation's plan version or a successor; it is a new evaluation and never changes its predecessor. One
///     evaluation has at most one open retest: a retest must use the predecessor's
///     <see cref="ControlEvaluationView.NextRetestEvaluationId" /> as its id, so competing starts meet on one stream.
/// </summary>
[Discriminator("bdgrz.control.evaluation.start", 2)]
public sealed record StartControlEvaluation(Uuid EvaluationId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid PlanVersionId, Uuid? RetestOfEvaluationId = null)
    : IRequest<ControlEvaluationView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest,
        ICallable
{
    Uuid IIdentifiedRequest.RequestId => EvaluationId;
}

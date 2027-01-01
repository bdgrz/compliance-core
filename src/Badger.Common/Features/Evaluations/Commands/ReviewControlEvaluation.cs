using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Retention.Models;
namespace Badger.Features.Evaluations.Commands;

/// <summary>
///     The independent reviewer's personal decision on the submitted round; HTTP-only. Only a program manager who is
///     not the evaluator may review, unless an approved waiver applies. <paramref name="CommandId" /> is the logical
///     operation identity and <paramref name="ExpectedRevision" /> the revision of this evaluation.
/// </summary>
[Discriminator("bdgrz.control.evaluation.review", 2)]
public sealed record ReviewControlEvaluation(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid EvaluationId, long ExpectedRevision, string Decision, string Rationale,
    Uuid? SeparationOfDutiesWaiverId = null)
    : IRequest<ControlEvaluationView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest,
        ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

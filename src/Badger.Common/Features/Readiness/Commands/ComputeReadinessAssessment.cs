using Cntryl.Portia;
using Badger.Features.Readiness.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Readiness.Commands;

/// <summary>
///     Computes the assessment of an admitted run on its own owner. The computation reads only the frozen
///     <see cref="ReadinessRunIntent" /> inputs and the rule version they name; it never reads a live source, so a
///     replay or a rerun after a crash produces the identical assessment.
/// </summary>
[Discriminator("bdgrz.readiness-assessment.compute", 1)]
public sealed record ComputeReadinessAssessment(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision,
    ImmutableContentRef Intent, Uuid ProgramId, Uuid AssessmentId)
    : IRequest<ReceiverOutcome>, IReadinessReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

using Cntryl.Portia;
using Badger.Features.Readiness.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Events;
using Badger.Features.Retention.Models;
namespace Badger.Features.Readiness.Commands;

/// <summary>
///     Appends <see cref="TypeIEntryDecisionRecorded" /> once every gap plan is held. The receiver re-derives the held
///     plan proofs, checks that the complete acknowledgement set, the proceed prerequisite and the single approved-entry
///     slot still hold at the decision instant, and refuses any difference.
/// </summary>
[Discriminator("bdgrz.program-readiness.complete-type-i-entry-decision", 1)]
public sealed record CompleteTypeIEntryDecision(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid ProgramId,
    Uuid AssessmentId, ImmutableContentRef PlanProofs)
    : IRequest<ReceiverOutcome>, IReadinessReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

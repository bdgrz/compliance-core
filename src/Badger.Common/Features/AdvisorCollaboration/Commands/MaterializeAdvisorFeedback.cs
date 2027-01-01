using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AdvisorCollaboration.Contracts;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Commands;

/// <summary>
///     Materializes one admitted feedback contribution on its own thread owner at revision one, also after the handoff
///     was revoked or closed. <paramref name="Source" /> is the <see cref="AdvisorFeedbackAdmitted" /> fact on the
///     handoff, <paramref name="Intent" /> its frozen <c>ChildAdmissionIntent</c> and <paramref name="Generation" /> the
///     selection generation at admission. The receiver verifies the source on the authoritative handoff before it
///     appends anything and never loads the live handoff to replay the contribution.
/// </summary>
[Discriminator("bdgrz.advisor-feedback.materialize", 1)]
public sealed record MaterializeAdvisorFeedback(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid HandoffId, Uuid FeedbackId)
    : IRequest<ReceiverOutcome>, IAdvisorReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Remediation.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Events;
namespace Badger.Features.Remediation.Commands;

/// <summary>
///     Materializes one admitted corrective action on its own owner at revision zero. <paramref name="Source" /> is the
///     <see cref="CorrectiveActionAdmitted" /> fact on the finding, <paramref name="Intent" /> its frozen
///     <c>ChildAdmissionIntent</c> and <paramref name="Generation" /> the finding generation at admission. The receiver
///     verifies the source on the authoritative finding before it appends anything.
/// </summary>
[Discriminator("bdgrz.corrective-action.materialize", 1)]
public sealed record MaterializeCorrectiveAction(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid FindingId, Uuid ActionId)
    : IRequest<ReceiverOutcome>, IFindingReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

using Cntryl.Portia;
using Badger.Features.AuditorRequests.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>
///     Materializes one admitted response draft on its own owner. <paramref name="Source" /> is the
///     <see cref="AuditorResponseAdmitted" /> fact on the request, <paramref name="Intent" /> its frozen
///     <c>ChildAdmissionIntent</c> and <paramref name="Generation" /> the request generation at admission. The receiver
///     verifies the source on the authoritative request before it appends anything.
/// </summary>
[Discriminator("bdgrz.auditor-response.materialize", 1)]
public sealed record MaterializeAuditorResponse(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RequestId,
    Uuid ResponseId)
    : IRequest<ReceiverOutcome>, IAuditorRequestReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

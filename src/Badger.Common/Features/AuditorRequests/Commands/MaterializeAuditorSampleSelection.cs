using Cntryl.Portia;
using Badger.Features.AuditorRequests.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>
///     Materializes one admitted sample selection on its own owner, after the request closed if need be, without
///     reopening the request. <paramref name="Source" /> is the <see cref="AuditorSampleSelectionAdmitted" /> fact and
///     <paramref name="Intent" /> its frozen <see cref="AuditorSampleSelectionIntent" />.
/// </summary>
[Discriminator("bdgrz.auditor-sample-selection.materialize", 1)]
public sealed record MaterializeAuditorSampleSelection(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid RequestId, Uuid SelectionId)
    : IRequest<ReceiverOutcome>, IAuditorRequestReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

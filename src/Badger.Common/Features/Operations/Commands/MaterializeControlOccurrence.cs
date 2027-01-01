using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Commands;

/// <summary>
///     Materializes one selected occurrence of the <c>ControlOccurrenceFanOut</c>. <paramref name="Source" /> is the
///     <see cref="DueControlOccurrencesGenerated" /> fact that selected it, <paramref name="Intent" /> the frozen
///     creation intent and <paramref name="OccurrenceId" /> the canonical identity derived from the tenant, program,
///     control and <paramref name="BusinessWindow" /> only. Two generators that select one window therefore append one
///     occurrence.
/// </summary>
[Discriminator("bdgrz.control-occurrence.materialize", 1)]
public sealed record MaterializeControlOccurrence(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid ProgramId, Uuid ControlId, ControlBusinessWindow BusinessWindow, Uuid OccurrenceId)
    : IRequest<ReceiverOutcome>, IControlOccurrenceReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}

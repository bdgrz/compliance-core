using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>
///     The finding accepted one corrective action for the current finding generation. <paramref name="Intent" />
///     is the frozen <c>ChildAdmissionIntent</c> that carries the complete action; the action owner is materialized
///     independently and the admission, not the materialization, is the authority. The logical id of
///     <paramref name="Operation" /> is the action id.
/// </summary>
[Discriminator("bdgrz.finding-aggregate.corrective-action-admitted", 1)]
public sealed record CorrectiveActionAdmitted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

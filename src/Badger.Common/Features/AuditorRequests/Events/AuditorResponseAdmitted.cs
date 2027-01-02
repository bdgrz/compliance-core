using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     The open request accepted one response draft for its current generation. <paramref name="Intent" /> is the frozen
///     <c>ChildAdmissionIntent</c> that carries the complete draft; the response owner is materialized independently,
///     and a later resolution drains it instead of discarding it. The logical id of <paramref name="Operation" /> is the
///     response id. <paramref name="SupersedesResponseId" /> is the earlier admitted response this one answers in place of.
/// </summary>
[Discriminator("bdgrz.auditor-request.auditor-response-admitted", 1)]
public sealed record AuditorResponseAdmitted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult,
    Uuid? SupersedesResponseId = null) : DomainEvent, INativeOperationFact;

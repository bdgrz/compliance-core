using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Events;

/// <summary>
///     The materialization of an admitted sample selection on its own owner, at revision one. <paramref name="Change" />
///     repeats the frozen <c>AuditorSampleSelectionIntent</c>, so the selection never rereads the request or the latest
///     population.
/// </summary>
[Discriminator("bdgrz.auditorrequests.sample-selection-recorded", 1)]
public sealed record SampleSelectionRecorded(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ImmutableContentRef Change, DateTimeOffset OccurredAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

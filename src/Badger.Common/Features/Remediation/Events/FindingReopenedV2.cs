using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>
///     A closed finding was reopened. The finding advances to the next generation; admitted actions and their history
///     are kept, and a closure accepted for an earlier generation can no longer close it.
/// </summary>
[Discriminator("bdgrz.finding.reopened", 3)]
public sealed record FindingReopenedV2(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long Revision, string Reason, ActorReference ReopenedBy, DateTimeOffset ReopenedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid? PreviousClosureId = null,
    long? PreviousProposalRevision = null) : DomainEvent, INativeOperationFact;

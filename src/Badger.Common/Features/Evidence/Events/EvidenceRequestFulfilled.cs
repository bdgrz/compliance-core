using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Events;

/// <summary>Fulfils a request by linking the evidence artifact that answers it; fulfilment is final.</summary>
[Discriminator("bdgrz.evidence.request.fulfilled", 2)]
public sealed record EvidenceRequestFulfilled(Uuid TenantId, Uuid ProgramId, Uuid EvidenceRequestId,
    long Revision, Uuid ArtifactId, ActorReference FulfilledBy, DateTimeOffset FulfilledAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

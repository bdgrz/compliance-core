using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>A proposed expectation was approved.</summary>
[Discriminator("bdgrz.access_expectation.approved", 2)]
public sealed record AccessExpectationApproved(Uuid TenantId, Uuid SystemInstanceId, long Revision,
    Uuid ExpectationId, ActorReference ApprovedBy, DateTimeOffset ApprovedAt,
    Uuid? SeparationOfDutiesWaiverId, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

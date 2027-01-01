using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Events;

/// <summary>The client resolved a feedback thread.</summary>
[Discriminator("bdgrz.advisor-feedback.resolved", 1)]
public sealed record AdvisorFeedbackResolved(Uuid TenantId, Uuid ProgramId, Uuid HandoffId, Uuid FeedbackId,
    ActorReference ResolvedBy, DateTimeOffset ResolvedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

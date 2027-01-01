using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Events;

/// <summary>The client responded on a feedback thread.</summary>
[Discriminator("bdgrz.advisor-feedback.responded", 2)]
public sealed record AdvisorFeedbackResponded(Uuid TenantId, Uuid ProgramId, Uuid HandoffId, Uuid FeedbackId,
    ImmutableContentRef Authored, ActorReference RespondedBy, DateTimeOffset RespondedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

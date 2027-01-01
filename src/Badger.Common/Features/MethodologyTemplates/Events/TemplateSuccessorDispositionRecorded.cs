using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Contracts;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.MethodologyTemplates.Events;

/// <summary>Pins one immutable application change and its original native outcome.</summary>
[Discriminator("bdgrz.methodologytemplates.template-successor-disposition-recorded", 3)]
public sealed record TemplateSuccessorDispositionRecorded(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    TemplateApplicationHeader Header, ImmutableContentRef Content, DateTimeOffset OccurredAt,
    OperationProvenance Operation, ImmutableContentRef FirstResponse, ImmutableContentRef OperationResult)
    : DomainEvent, ITemplateApplicationFact;

using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.MethodologyTemplates.Events;

/// <summary>Records the exact accepted contribution content without copying a retained read snapshot.</summary>
[Discriminator("bdgrz.methodologytemplates.methodology-template-contribution-accepted", 3)]
public sealed record MethodologyTemplateContributionAccepted(Uuid TenantId, Uuid SubjectId, long Revision,
    Uuid ActorMemberId, Uuid ActingUserId, ImmutableContentRef Content, DateTimeOffset OccurredAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;

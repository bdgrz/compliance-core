using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.MethodologyTemplates.Contracts;

public interface ITemplateApplicationFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid SubjectId { get; }
    long Revision { get; }
    Uuid? ActorMemberId { get; }
    TemplateApplicationHeader Header { get; }
    ImmutableContentRef Content { get; }
    DateTimeOffset OccurredAt { get; }
    ImmutableContentRef OperationResult { get; }
}

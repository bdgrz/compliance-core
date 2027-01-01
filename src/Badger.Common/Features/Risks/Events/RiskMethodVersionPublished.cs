using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Events;

/// <summary>One immutable method publication, with its original operation and result.</summary>
[Discriminator("bdgrz.risk.method.version_published", 2)]
public sealed record RiskMethodVersionPublished(Uuid TenantId, Uuid ProgramId, long PublishedVersion,
    ImmutableContentRef Content, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;

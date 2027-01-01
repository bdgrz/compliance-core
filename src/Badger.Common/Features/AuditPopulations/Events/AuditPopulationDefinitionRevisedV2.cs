using Cntryl.Portia;
using Badger.Features.AuditPopulations.Contracts;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AuditPopulations.Events;

/// <summary>Complete immutable local decision; occupied inline prior versions retain their exact unqualified tags.</summary>
[Discriminator("bdgrz.auditpopulations.audit-population-definition-revised", 2)]
public sealed record AuditPopulationDefinitionRevisedV2(Uuid TenantId, Uuid ProgramId, Uuid SubjectId, AuditPopulationHeader Header, ImmutableContentRef CurrentContent, ImmutableContentRef Command, ImmutableContentRef SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, IAuditPopulationNativeFact;

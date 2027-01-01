using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Commands;

/// <summary>Defines a population against one exact frozen Type II period close.</summary>
[Discriminator("bdgrz.audit-populations.define-audit-population", 2)]
public sealed record DefineAuditPopulation(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid DefinitionId,
    Uuid PeriodId,
    Uuid PeriodCloseId,
    AuditPopulationDefinitionContent Definition) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;

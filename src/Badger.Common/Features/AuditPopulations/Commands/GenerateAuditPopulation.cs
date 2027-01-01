using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Commands;

/// <summary>Records the generate audit population intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.audit-populations.generate-audit-population", 1)]
public sealed record GenerateAuditPopulation(Uuid TenantId, Uuid ProgramId, Uuid DefinitionId, Uuid PeriodCloseId, string GenerationKey) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.audit-populations.get-population-reconciliation", 1)]
public sealed record GetPopulationReconciliation(Uuid TenantId, Uuid ProgramId, Uuid PopulationReconciliationId)
    : IRequest<PopulationReconciliationView>, IProgramReadRequest, ICallable;

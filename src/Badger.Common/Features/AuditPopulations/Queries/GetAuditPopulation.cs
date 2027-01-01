using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.audit-populations.get-audit-population", 1)]
public sealed record GetAuditPopulation(Uuid TenantId, Uuid ProgramId, Uuid AuditPopulationId)
    : IRequest<AuditPopulationView>, IProgramReadRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.audit-populations.get-observation-period-close", 1)]
public sealed record GetObservationPeriodClose(Uuid TenantId, Uuid ProgramId, Uuid ObservationPeriodCloseId)
    : IReadOnlyRequest, IRequest<ObservationPeriodCloseView>, IProgramReadRequest, ICallable;

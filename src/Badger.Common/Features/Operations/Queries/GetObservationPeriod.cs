using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.operations.get-observation-period", 1)]
public sealed record GetObservationPeriod(Uuid TenantId, Uuid ProgramId, Uuid ObservationPeriodId)
    : IReadOnlyRequest, IRequest<ObservationPeriodView>, IProgramReadRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

/// <summary>Reads one source observation with restricted fields disclosed only by explicit field grants.</summary>
[Discriminator("bdgrz.workforce.source.get", 1)]
public sealed record GetWorkforceSourceObservation(Uuid TenantId, Uuid ObservationId,
    long? MinimumRevision = null) : IReadOnlyRequest, IRequest<WorkforceSourceView>, IWorkforceRequest, ICallable;

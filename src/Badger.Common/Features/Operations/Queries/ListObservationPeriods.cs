using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.operations.list-observation-periods", 1)]
public sealed record ListObservationPeriods(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ObservationPeriodSummaryView>>, IProgramReadRequest, ICallable;

using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     A system instance's expectations, expectation exceptions, and population exceptions, composed from their
///     independent owners. There is no system-wide revision: each expectation carries its own line revision.
/// </summary>
public sealed record AccessExpectationsView(Uuid TenantId, Uuid SystemInstanceId,
    IReadOnlyList<AccessExpectationView> Expectations,
    IReadOnlyList<AccessExpectationExceptionView> Exceptions,
    IReadOnlyList<AccessPopulationExceptionView> PopulationExceptions);

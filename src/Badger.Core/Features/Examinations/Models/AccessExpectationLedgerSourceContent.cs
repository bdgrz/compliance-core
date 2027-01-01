using Cntryl.Portia;
using Badger.Features.AccessReviews.Models;
namespace Badger.Features.Examinations.Models;

sealed record AccessExpectationLedgerSourceContent(DateOnly AsOf, Uuid SystemInstanceId,
    IReadOnlyList<AccessExpectationView> Expectations,
    IReadOnlyList<AccessExpectationExceptionView> Exceptions,
    IReadOnlyList<AccessPopulationExceptionView> PopulationExceptions);

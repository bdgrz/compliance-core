using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Submits one source-qualified criterion-summary correction.</summary>
public sealed class CorrectCriterionSummaryHandler(CriteriaEntryOperations operations)
    : IRequestHandler<CorrectCriterionSummary, CriteriaOperationReceipt>
{
    public ValueTask<Result<CriteriaOperationReceipt>> HandleAsync(
        IRequestContext<CorrectCriterionSummary> context, CancellationToken ct) => operations.CorrectSummaryAsync(context, ct);
}

using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Submits one source-qualified structural criterion proposal.</summary>
public sealed class ProposeCriterionChangeHandler(CriteriaEntryOperations operations)
    : IRequestHandler<ProposeCriterionChange, CriteriaOperationReceipt>
{
    public ValueTask<Result<CriteriaOperationReceipt>> HandleAsync(
        IRequestContext<ProposeCriterionChange> context, CancellationToken ct) => operations.ProposeAsync(context, ct);
}

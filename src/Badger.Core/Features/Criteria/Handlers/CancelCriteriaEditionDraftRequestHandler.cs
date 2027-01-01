using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Admits and executes the exact criteria edition operation.</summary>
public sealed class CancelCriteriaEditionDraftRequestHandler(CriteriaEditionOperations operations)
    : IRequestHandler<CancelCriteriaEditionDraftRequest, CriteriaOperationReceipt>
{
    public ValueTask<Result<CriteriaOperationReceipt>> HandleAsync(IRequestContext<CancelCriteriaEditionDraftRequest> context, CancellationToken ct) =>
        operations.CancelDraftAsync(context, ct);
}

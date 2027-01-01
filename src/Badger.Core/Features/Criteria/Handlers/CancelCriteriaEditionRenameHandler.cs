using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Admits and executes the exact criteria edition operation.</summary>
public sealed class CancelCriteriaEditionRenameHandler(CriteriaEditionOperations operations)
    : IRequestHandler<CancelCriteriaEditionRename, CriteriaOperationReceipt>
{
    public ValueTask<Result<CriteriaOperationReceipt>> HandleAsync(IRequestContext<CancelCriteriaEditionRename> context, CancellationToken ct) =>
        operations.CancelRenameAsync(context, ct);
}

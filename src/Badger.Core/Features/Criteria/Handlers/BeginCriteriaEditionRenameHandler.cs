using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Admits and executes the exact criteria edition operation.</summary>
public sealed class BeginCriteriaEditionRenameHandler(CriteriaEditionOperations operations)
    : IRequestHandler<BeginCriteriaEditionRename, CriteriaOperationReceipt>
{
    public ValueTask<Result<CriteriaOperationReceipt>> HandleAsync(IRequestContext<BeginCriteriaEditionRename> context, CancellationToken ct) =>
        operations.RenameAsync(context, ct);
}

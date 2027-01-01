using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Submits a source-checked edition metadata field proposal.</summary>
public sealed class SetCriteriaEditionFieldHandler(CriteriaEditionValueOperations operations)
    : IRequestHandler<SetCriteriaEditionField, CriteriaOperationReceipt>
{
    public ValueTask<Result<CriteriaOperationReceipt>> HandleAsync(IRequestContext<SetCriteriaEditionField> context,
        CancellationToken ct) => operations.SetFieldAsync(context, ct);
}

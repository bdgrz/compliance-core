using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Submits a source-checked edition support disclosure proposal.</summary>
public sealed class SetCriteriaEditionDisclosureHandler(CriteriaEditionValueOperations operations)
    : IRequestHandler<SetCriteriaEditionDisclosure, CriteriaOperationReceipt>
{
    public ValueTask<Result<CriteriaOperationReceipt>> HandleAsync(IRequestContext<SetCriteriaEditionDisclosure> context,
        CancellationToken ct) => operations.SetDisclosureAsync(context, ct);
}

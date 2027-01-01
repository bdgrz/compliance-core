using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Admits and executes the exact criteria edition operation.</summary>
public sealed class ChooseInitialEditionLabelHandler(CriteriaEditionOperations operations)
    : IRequestHandler<ChooseInitialEditionLabel, CriteriaOperationReceipt>
{
    public ValueTask<Result<CriteriaOperationReceipt>> HandleAsync(IRequestContext<ChooseInitialEditionLabel> context, CancellationToken ct) =>
        operations.ChooseLabelAsync(context, ct);
}

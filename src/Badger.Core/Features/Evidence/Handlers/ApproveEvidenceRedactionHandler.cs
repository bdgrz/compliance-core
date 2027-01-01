using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Commands;
namespace Badger.Features.Evidence.Handlers;

sealed class ApproveEvidenceRedactionHandler(EvidenceRedactionOperations operations)
    : IRequestHandler<ApproveEvidenceRedaction, EvidenceRedactionView>
{
    public ValueTask<Result<EvidenceRedactionView>> HandleAsync(IRequestContext<ApproveEvidenceRedaction> context, CancellationToken ct) =>
        operations.ApproveAsync(context, ct);
}

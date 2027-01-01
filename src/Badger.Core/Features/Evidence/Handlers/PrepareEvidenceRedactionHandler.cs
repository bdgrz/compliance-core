using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Commands;
namespace Badger.Features.Evidence.Handlers;

sealed class PrepareEvidenceRedactionHandler(EvidenceRedactionOperations operations)
    : IRequestHandler<PrepareEvidenceRedaction, EvidenceRedactionView>
{
    public ValueTask<Result<EvidenceRedactionView>> HandleAsync(IRequestContext<PrepareEvidenceRedaction> context, CancellationToken ct) =>
        operations.PrepareAsync(context, ct);
}

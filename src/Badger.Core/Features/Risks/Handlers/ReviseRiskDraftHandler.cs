using Cntryl.Portia;
using Badger.Features.Risks.Services;
using Badger.Features.Risks.Commands;
namespace Badger.Features.Risks.Handlers;

public sealed class ReviseRiskDraftHandler(RiskDraftOperations operations) : IRequestHandler<ReviseRiskDraft>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseRiskDraft> context, CancellationToken ct) => operations.ReviseAsync(context, ct);
}

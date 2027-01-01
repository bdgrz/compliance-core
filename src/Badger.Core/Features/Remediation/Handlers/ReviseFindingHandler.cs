using Cntryl.Portia;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Handlers;

/// <summary>Refuses the retired generic writer while keeping its historical request contract decodable.</summary>
public sealed class ReviseFindingHandler : IRequestHandler<ReviseFinding, FindingView>
{
    public ValueTask<Result<FindingView>> HandleAsync(IRequestContext<ReviseFinding> context, CancellationToken ct) =>
        ValueTask.FromResult(Result<FindingView>.Failure(new RequestError(RequestErrorKind.Validation,
            "Generic finding revision is retired; use ReviseFindingAnalysis and the named ownership commands.")));
}

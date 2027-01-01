using Cntryl.Portia;
using Badger.Features.Risks.Services;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Handlers;

public sealed class CreateRiskDraftHandler(RiskDraftOperations operations) : IRequestHandler<CreateRiskDraft, RiskRegistration>
{
    public ValueTask<Result<RiskRegistration>> HandleAsync(IRequestContext<CreateRiskDraft> context, CancellationToken ct) =>
        operations.CreateAsync(context, ct);
}

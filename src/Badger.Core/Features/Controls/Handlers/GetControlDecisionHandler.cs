using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
namespace Badger.Features.Controls.Handlers;

public sealed class GetControlDecisionHandler(ControlActivationSource source)
    : IRequestHandler<GetControlDecision, ControlDecisionView>
{
    public async ValueTask<Result<ControlDecisionView>> HandleAsync(
        IRequestContext<GetControlDecision> context, CancellationToken ct)
    {
        var request = context.Request;
        var control = await source.LoadAsync(request.TenantId, request.ProgramId,
            request.ControlId, ct).ConfigureAwait(false);
        if (!control.IsSuccess)
            return Result<ControlDecisionView>.Failure(control.Error);
        var decision = control.Value.ReadDecisions()
            .FirstOrDefault(decision => decision.DecisionId == request.DecisionId);
        return decision is not null
            ? Result<ControlDecisionView>.Success(decision)
            : Result<ControlDecisionView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The control decision was not found."));
    }
}

using Cntryl.Portia;
using Badger.Features.FirmServices.Aggregates;
using Badger.Features.FirmServices.Commands;
using Badger.Features.FirmServices.Models;
using Badger.Features.FirmServices.Services;
namespace Badger.Features.FirmServices.Handlers;

/// <summary>Records one explicit operator duty decision; client role grants confer no such authority.</summary>
sealed class RevokePartnerDesignationHandler(IAggregateExecutor executor, FirmServicesAuthority authority, TimeProvider clock)
    : IRequestHandler<RevokePartnerDesignation, PartnerDesignationView>
{
    public async ValueTask<Result<PartnerDesignationView>> HandleAsync(IRequestContext<RevokePartnerDesignation> context,
        CancellationToken ct)
    {
        var actor = await authority.RequireOperatorAsync(context.Actor, ct).ConfigureAwait(false);
        if (!actor.IsSuccess)
            return Result<PartnerDesignationView>.Failure(actor.Error!);
        var request = context.Request;
        var at = clock.GetUtcNow();
        return await executor.ExecuteAsync(new PartnerDesignation(request.UserId, request.Duty, request.CommandId),
            owner =>
            {
                var result = owner.Revoke(request, actor.Value, at);
                return result.IsSuccess ? AggregateOutcome.Commit(result) : AggregateOutcome.Discard(result);
            }, context, ct).ConfigureAwait(false);
    }
}

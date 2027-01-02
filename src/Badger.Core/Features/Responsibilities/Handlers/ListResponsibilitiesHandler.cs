using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Readers;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Responsibilities.Queries;
namespace Badger.Features.Responsibilities.Handlers;

public sealed class ListResponsibilitiesHandler(IResponsibilitySetDirectory directory,
    IResponsibilityScopeValidator scopeValidator)
    : IRequestHandler<ListResponsibilities, ResponsibilitySetView>
{
    public async ValueTask<Result<ResponsibilitySetView>> HandleAsync(
        IRequestContext<ListResponsibilities> context, CancellationToken ct)
    {
        var request = context.Request;
        var validation = await scopeValidator.ValidateAsync(request.TenantId, request.Scope, ct)
            .ConfigureAwait(false);
        if (!validation.IsSuccess)
            return Result<ResponsibilitySetView>.Failure(validation.Error);
        if (request.MinimumRevision is < 1)
            return Result<ResponsibilitySetView>.Failure(new RequestError(
                RequestErrorKind.Validation, "The minimum responsibility revision must be positive."));
        var view = await directory.GetAsync(request.TenantId, request.Scope, ct)
            .ConfigureAwait(false);
        if (request.MinimumRevision is { } minimum && (view?.Revision ?? 0) < minimum)
            return Result<ResponsibilitySetView>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The responsibility projection has not reached revision {minimum}.", isTransient: true));
        if (view is null)
            return Result<ResponsibilitySetView>.Success(new ResponsibilitySetView(
                request.TenantId, ResponsibilitySet.IdFor(request.TenantId, request.Scope),
                request.Scope, 0, []));
        if (view.TenantId != request.TenantId || view.Scope != request.Scope ||
            view.SetId != ResponsibilitySet.IdFor(request.TenantId, request.Scope))
            return Result<ResponsibilitySetView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The responsibility projection has an invalid scope."));
        return Result<ResponsibilitySetView>.Success(view);
    }
}

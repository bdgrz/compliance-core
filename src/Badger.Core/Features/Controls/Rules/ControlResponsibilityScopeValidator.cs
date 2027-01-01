using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Controls.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Controls.Rules;

sealed class ControlResponsibilityScopeValidator(ControlReader controlSources)
{
    public ValueTask<Result> ValidateAsync(Uuid tenantId, ResponsibilityScope scope,
        CancellationToken ct = default) =>
        ControlSourceFailures.ClassifyAsync(() => ValidateCoreAsync(tenantId, scope, ct));

    async ValueTask<Result> ValidateCoreAsync(Uuid tenantId, ResponsibilityScope scope,
        CancellationToken ct = default)
    {
        var control = await controlSources.ReadAsync(tenantId, scope.RecordId, ct)
            .ConfigureAwait(false);
        if (!control.IsVisible)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The responsibility source record was not found."));
        return control.IsCurrentResponsibilityScope(scope)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Responsibilities must target the current exact control draft revision."));
    }
}

using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Boundaries.Rules;

sealed class BoundaryResponsibilityScopeValidator(BoundaryReader boundaries)
    : IResponsibilityScopeValidator
{
    public async ValueTask<Result> ValidateAsync(Uuid tenantId, ResponsibilityScope scope,
        CancellationToken ct = default)
    {
        try
        {
            if (!StringComparer.Ordinal.Equals(scope.RecordType, "boundary"))
                return Result.Failure(new RequestError(RequestErrorKind.Validation,
                    "The responsibility record type is not supported."));
            var boundary = await boundaries.ReadAsync(tenantId, scope.RecordId, ct).ConfigureAwait(false);
            if (!boundary.IsCreated || !boundary.IsVisible)
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The responsibility source record was not found."));
            return boundary.DraftVersionId == scope.VersionId &&
                   boundary.DraftRevision == scope.Revision
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "Responsibilities must target the current exact boundary draft revision."));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result.Failure(BoundaryReadFailure.Of(failure));
        }
    }
}

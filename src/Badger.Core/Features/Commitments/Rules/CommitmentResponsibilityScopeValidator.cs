using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Commitments.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Commitments.Rules;

sealed class CommitmentResponsibilityScopeValidator(CommitmentReader commitments)
{
    public async ValueTask<Result> ValidateAsync(Uuid tenantId, ResponsibilityScope scope,
        CancellationToken ct = default)
    {
        try
        {
            var draft = await commitments.ReadAsync(tenantId, scope.RecordId, ct).ConfigureAwait(false);
            if (!draft.IsCreated)
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The responsibility source record was not found."));
            return draft.IsCurrentResponsibilityScope(scope)
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "Responsibilities must target the current exact pending commitment revision."));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result.Failure(CommitmentReadFailure.Of(failure));
        }
    }
}

using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Commitments.Readers;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Commitments.History;

public sealed class CommitmentDraftHistoryReadConsistency(
    ICommitmentDraftHistoryDirectoryReader directory, CommitmentReader commitments)
{
    public async ValueTask<Result> EnsureAsync(Uuid tenantId, Uuid programId, Uuid draftId,
        long? minimumDraftRevision, CancellationToken ct)
    {
        try
        {
            if (minimumDraftRevision is < 1)
                return Result.Failure(new RequestError(RequestErrorKind.Validation,
                    "The minimum draft revision must be positive."));
            var source = await commitments.ReadAsync(tenantId, programId, draftId, ct).ConfigureAwait(false);
            if (!source.IsCreated || source.ProgramId != programId)
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The draft was not found."));
            if (minimumDraftRevision is { } minimum && source.Revision < minimum)
                return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    $"The draft source has not reached revision {minimum}.", isTransient: true));
            var latest = await directory.GetRevisionAsync(tenantId, draftId, source.Revision, ct)
                .ConfigureAwait(false);
            return latest is not null && latest.TenantId == tenantId &&
                   latest.ProgramId == programId && latest.DraftId == draftId &&
                   latest.Revision == source.Revision
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The draft history projection has not reached the source.", isTransient: true));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result.Failure(CommitmentReadFailure.Of(failure));
        }
    }
}

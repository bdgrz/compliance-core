using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Projections;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Readers;
namespace Badger.Features.Commitments.Services;

/// <summary>Reads immutable effective versions after proving the projection reached the source.</summary>
public sealed class CommitmentVersionReadConsistency(ICommitmentDraftDirectoryReader directory,
    CommitmentReader commitments)
{
    public async ValueTask<Result<CommitmentReadSnapshot>> SourceAsync(Uuid tenantId, Uuid programId,
        Uuid draftId, CancellationToken ct)
    {
        try
        {
            var source = await commitments.ReadAsync(tenantId, programId, draftId, ct).ConfigureAwait(false);
            return !source.IsCreated || source.ProgramId != programId
                ? Result<CommitmentReadSnapshot>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The draft was not found."))
                : Result<CommitmentReadSnapshot>.Success(source);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<CommitmentReadSnapshot>.Failure(CommitmentReadFailure.Of(failure));
        }
    }

    public async ValueTask<Result<CommitmentVersionView>> GetAsync(Uuid tenantId,
        Uuid programId, Uuid draftId, long version, CancellationToken ct)
    {
        try
        {
            if (version < 1)
                return Result<CommitmentVersionView>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The version must be positive."));
            var source = await SourceAsync(tenantId, programId, draftId, ct).ConfigureAwait(false);
            if (!source.IsSuccess)
                return Result<CommitmentVersionView>.Failure(source.Error);
            if (version > source.Value.EffectiveVersionCount)
                return Result<CommitmentVersionView>.Failure(new RequestError(
                    RequestErrorKind.NotFound, "The commitment version was not found."));
            var view = await directory.GetVersionAsync(tenantId, draftId, version, ct)
                .ConfigureAwait(false);
            return view is not null && view.TenantId == tenantId && view.ProgramId == programId &&
                   view.DraftId == draftId
                ? Result<CommitmentVersionView>.Success(view)
                : Result<CommitmentVersionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The commitment version projection has not reached the source.",
                    isTransient: true));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<CommitmentVersionView>.Failure(CommitmentReadFailure.Of(failure));
        }
    }

    /// <summary>Proves the projection holds the latest decision the source recorded, whether or not it made a version.</summary>
    public async ValueTask<Result> EnsureDecisionsAsync(Uuid tenantId, Uuid programId,
        Uuid draftId, CancellationToken ct)
    {
        try
        {
            var source = await SourceAsync(tenantId, programId, draftId, ct).ConfigureAwait(false);
            if (!source.IsSuccess)
                return Result.Failure(source.Error);
            if (source.Value.ReadDecisions() is not [.., var latest])
                return Result.Success;
            return await directory.GetDecisionAsync(tenantId, draftId, latest.DecisionId, ct).ConfigureAwait(false) is null
                ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The commitment decision projection has not reached the source.", isTransient: true))
                : Result.Success;
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result.Failure(CommitmentReadFailure.Of(failure));
        }
    }

    public async ValueTask<Result> EnsureVersionsAsync(Uuid tenantId, Uuid programId,
        Uuid draftId, CancellationToken ct)
    {
        try
        {
            var source = await SourceAsync(tenantId, programId, draftId, ct).ConfigureAwait(false);
            if (!source.IsSuccess)
                return Result.Failure(source.Error);
            if (source.Value.EffectiveVersionCount == 0)
                return Result.Success;
            var latest = await GetAsync(tenantId, programId, draftId,
                source.Value.EffectiveVersionCount, ct).ConfigureAwait(false);
            return latest.IsSuccess ? Result.Success : Result.Failure(latest.Error);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result.Failure(CommitmentReadFailure.Of(failure));
        }
    }
}

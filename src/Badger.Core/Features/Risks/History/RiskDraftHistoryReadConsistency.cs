using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Risks.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.History;

public sealed class RiskDraftHistoryReadConsistency(IRiskDraftHistoryDirectoryReader directory,
    IAggregateReader reader)
{
    public async ValueTask<Result> EnsureAsync(Uuid tenantId, Uuid programId, Uuid riskId,
        long? minimumRiskRevision, CancellationToken ct)
    {
        try
        {
            if (minimumRiskRevision is < 1)
                return Result.Failure(new RequestError(RequestErrorKind.Validation,
                    "The minimum risk draft revision must be positive."));
            var source = await reader.HydrateAsync(new RiskDraft(tenantId, riskId), ct)
                .ConfigureAwait(false);
            if (!source.IsCreated || source.ProgramId != programId)
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The risk draft was not found."));
            if (minimumRiskRevision is { } minimum && source.Revision < minimum)
                return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    $"The risk draft source has not reached revision {minimum}.", isTransient: true));
            var current = await directory.GetRevisionAsync(tenantId, riskId, source.Revision, ct)
                .ConfigureAwait(false);
            return current is not null && current.TenantId == tenantId &&
                   current.ProgramId == programId && current.RiskId == riskId &&
                   current.Revision == source.Revision
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The risk draft history projection has not reached the current source revision.",
                    isTransient: true));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result.Failure(RiskDraftReadFailure.Of(failure));
        }
    }
}

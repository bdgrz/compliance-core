using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Queries;
namespace Badger.Features.Commitments.Handlers;

public sealed class GetEffectiveCommitmentVersionHandler(
    CommitmentVersionReadConsistency consistency)
    : IRequestHandler<GetEffectiveCommitmentVersion, CommitmentVersionView>
{
    public async ValueTask<Result<CommitmentVersionView>> HandleAsync(
        IRequestContext<GetEffectiveCommitmentVersion> context, CancellationToken ct)
    {
        var request = context.Request;
        var source = await consistency.SourceAsync(request.TenantId, request.ProgramId,
            request.DraftId, ct).ConfigureAwait(false);
        if (!source.IsSuccess)
            return Result<CommitmentVersionView>.Failure(source.Error);
        return source.Value.EffectiveVersionOn(request.EffectiveOn) is { } version
            ? await consistency.GetAsync(request.TenantId, request.ProgramId, request.DraftId,
                version, ct).ConfigureAwait(false)
            : Result<CommitmentVersionView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "No commitment version was effective on that date."));
    }
}

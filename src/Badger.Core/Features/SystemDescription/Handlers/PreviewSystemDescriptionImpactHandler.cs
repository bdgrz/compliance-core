using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Queries;
using Badger.Features.SystemDescription.Readers;
namespace Badger.Features.SystemDescription.Handlers;

public sealed class PreviewSystemDescriptionImpactHandler(SystemDescriptionReader descriptions, SystemDescriptionReadConsistency consistency, TimeProvider clock)
    : IRequestHandler<PreviewSystemDescriptionImpact, SystemDescriptionImpactPreview>
{
    public async ValueTask<Result<SystemDescriptionImpactPreview>> HandleAsync(IRequestContext<PreviewSystemDescriptionImpact> context, CancellationToken ct)
    {
        var r = context.Request;
        try
        {
            var read = await descriptions.ReadAsync(r.TenantId, r.ProgramId, r.SystemDescriptionId, ct).ConfigureAwait(false);
            if (read.CurrentVersion is not { } current)
                return Result<SystemDescriptionImpactPreview>.Failure(new RequestError(RequestErrorKind.NotFound, "The system description was not found."));
            var affected = current.Content.Sources.Select(item => item.RecordId).Concat(current.Content.PeriodChanges.Select(item => item.ChangeId))
                .Concat(current.Content.SignificantChangeIds).Concat(read.View.Bindings.Select(item => item.SnapshotId))
                .Concat(new[] { current.Scope.TypeIBaselineId ?? Uuid.Empty, current.Scope.CloseSnapshotId ?? Uuid.Empty })
                .Where(item => item != Uuid.Empty).Distinct().OrderBy(item => item.ToString(), StringComparer.Ordinal).ToArray();
            var result = new SystemDescriptionImpactPreview(r.TenantId, r.ProgramId,
                $"Version {current.Version} references {current.Content.Sources.Count} exact source versions and {current.Content.PeriodChanges.Count} period changes.", affected, clock.GetUtcNow());
            var confirmed = await consistency.ConfirmAsync(read, ct).ConfigureAwait(false);
            return confirmed.IsSuccess ? Result<SystemDescriptionImpactPreview>.Success(result) : Result<SystemDescriptionImpactPreview>.Failure(confirmed.Error!);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<SystemDescriptionImpactPreview>.Failure(SystemDescriptionReadFailure.Of(failure));
        }
    }
}

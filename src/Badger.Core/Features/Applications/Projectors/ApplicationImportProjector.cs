using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Projections;
namespace Badger.Features.Applications.Projectors;

public sealed partial class ApplicationImportProjector(IApplicationImportDirectoryProjection projection,
    IImmutableContentStore content)
    : IProjector, IProjectorHandler<ApplicationImportStaged>,
        IProjectorHandler<ApplicationImportCanceled>, IProjectorHandler<ApplicationImportRowCorrelated>,
        IProjectorHandler<ApplicationImportFailed>, IProjectorHandler<ApplicationImportPlanSealed>,
        IProjectorHandler<ApplicationImportExecutionAuthorized>, IProjectorHandler<ApplicationImportCancellationAccepted>,
        IProjectorHandler<ApplicationImportCommitted>, IProjectorHandler<ApplicationImportRetirementProposalSealed>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportStaged> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        IReadOnlyList<ApplicationImportStagedRow> rows;
        try
        {
            rows = (await ApplicationImportContent.ReadAsync<ApplicationImportRowsManifest>(content, ev.TenantId,
                ev.RowsManifest, ct).ConfigureAwait(false)).Rows;
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new InvalidOperationException(
                $"The staged rows cannot be projected before their immutable content verifies: {exception.Message}");
        }

        await projection.ApplyStagedAsync(ev, rows, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportCanceled> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportRowCorrelated> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportFailed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportPlanSealed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportExecutionAuthorized> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportCancellationAccepted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportRetirementProposalSealed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationImportCommitted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        if (context.Identity.Pattern.Realm != ev.TenantId.ToString())
            throw new InvalidOperationException("An import commit must belong to its tenant projection workload.");
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}

using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Projectors;

public sealed partial class ApplicationDirectoryProjector(IApplicationDirectoryProjection projection, IAggregateReader reader,
    IImmutableContentStore content)
    : IProjector,
      IProjectorHandler<ApplicationDeclared>, IProjectorHandler<ApplicationRevised>,
      IProjectorHandler<SystemInstanceDeclared>, IProjectorHandler<SystemInstanceRegistered>,
      IProjectorHandler<SystemInstanceRevised>, IProjectorHandler<ApplicationRetired>,
      IProjectorHandler<SystemInstanceRetired>,
      IProjectorHandler<ApplicationImportCommitted>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationDeclared> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationRevised> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<SystemInstanceDeclared> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<SystemInstanceRevised> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ApplicationRetired> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<SystemInstanceRetired> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<SystemInstanceRegistered> context,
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
        var batch = await reader.HydrateAsync(new ApplicationImportBatch(ev.TenantId, ev.BatchId), ct)
            .ConfigureAwait(false);
        if (batch.Committed is not { Metadata: { } metadata } marker || marker != ev ||
            batch.CommittedStreamPosition < metadata.AggregateVersion)
            throw new InvalidOperationException("The import projection requires a durable authoritative batch commit.");
        ImportFrozenPlanIntent plan;
        IReadOnlyList<ApplicationImportPlannedRow> rows;
        IReadOnlyList<ApplicationImportEffectProof> proofs;
        try
        {
            plan = await ApplicationImportContent.ReadAsync<ImportFrozenPlanIntent>(content, ev.TenantId, marker.Intent, ct)
                .ConfigureAwait(false);
            rows = await ApplicationImportContent.ReadAsync<IReadOnlyList<ApplicationImportPlannedRow>>(content,
                ev.TenantId, marker.FrozenRows, ct).ConfigureAwait(false);
            proofs = await ApplicationImportContent.ReadAsync<IReadOnlyList<ApplicationImportEffectProof>>(content,
                ev.TenantId, marker.EffectsManifest, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new InvalidOperationException(
                $"The import projection requires verified immutable commit content: {exception.Message}");
        }

        foreach (var proof in proofs)
        {
            var target = await reader.HydrateAsync(new DeclaredApplication(ev.TenantId, proof.ApplicationId), ct)
                .ConfigureAwait(false);
            var effect = target.GetPendingImportEffect(ev.BatchId, proof.RowId);
            if (effect?.Metadata is not { } effectMetadata || effectMetadata.EventId != proof.EventId ||
                effectMetadata.AggregateVersion != proof.EventVersion ||
                target.CommittedStreamPosition < proof.EventVersion)
                throw new InvalidOperationException("The committed import target proof is missing or differs from its batch.");
        }

        await projection.ApplyCommittedImportAsync(ev, plan, rows, proofs, ct).ConfigureAwait(false);
        return Result.Success;
    }
}

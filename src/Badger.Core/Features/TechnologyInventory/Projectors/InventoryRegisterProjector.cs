using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.TechnologyInventory.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.TechnologyInventory.Events;
using Badger.Features.TechnologyInventory.Projections;
namespace Badger.Features.TechnologyInventory.Projectors;

/// <summary>
///     Projects applied location and operational process facts, reading the complete content each one references.
///     Accepted and canceled changes are process facts, not versions, and project nothing.
/// </summary>
public sealed partial class InventoryRegisterProjector(IInventoryRegisterProjection projection,
    IImmutableContentStore content)
    : IProjector,
        IProjectorHandler<LocationRevisionRecorded>,
        IProjectorHandler<OperationalProcessRevisionRecorded>,
        IProjectorHandler<LocationChangeAccepted>,
        IProjectorHandler<LocationChangeCanceled>,
        IProjectorHandler<OperationalProcessChangeAccepted>,
        IProjectorHandler<OperationalProcessChangeCanceled>
{
    /// <inheritdoc />
    public async ValueTask<Result> HandleAsync(IProjectorContext<LocationRevisionRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, await ReadAsync(ev.TenantId, ev.ContentContent,
            ComplianceCoreJsonContext.Default.LocationContent, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
        return Result.Success;
    }

    /// <inheritdoc />
    public async ValueTask<Result> HandleAsync(IProjectorContext<OperationalProcessRevisionRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, await ReadAsync(ev.TenantId, ev.ContentContent,
            ComplianceCoreJsonContext.Default.OperationalProcessContent, ct).ConfigureAwait(false), ct)
            .ConfigureAwait(false);
        return Result.Success;
    }

    /// <inheritdoc />
    public ValueTask<Result> HandleAsync(IProjectorContext<LocationChangeAccepted> context, CancellationToken ct) =>
        ValueTask.FromResult(Result.Success);

    /// <inheritdoc />
    public ValueTask<Result> HandleAsync(IProjectorContext<LocationChangeCanceled> context, CancellationToken ct) =>
        ValueTask.FromResult(Result.Success);

    /// <inheritdoc />
    public ValueTask<Result> HandleAsync(IProjectorContext<OperationalProcessChangeAccepted> context,
        CancellationToken ct) =>
        ValueTask.FromResult(Result.Success);

    /// <inheritdoc />
    public ValueTask<Result> HandleAsync(IProjectorContext<OperationalProcessChangeCanceled> context,
        CancellationToken ct) =>
        ValueTask.FromResult(Result.Success);

    async ValueTask<T> ReadAsync<T>(Uuid tenantId, ImmutableContentRef reference,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info, CancellationToken ct) where T : class
    {
        var bytes = await content.ReadVerifiedAsync(tenantId.ToString(), reference, ct).ConfigureAwait(false);
        return JsonSerializer.Deserialize(bytes.Span, info)
            ?? throw new ImmutableContentIntegrityException("The inventory register content is empty.");
    }
}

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
using Badger.Features.Providers.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Events;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Providers.Projectors;

/// <summary>
///     Projects applied provider facts, reading the complete content each one references. Accepted and canceled
///     changes are process facts, not provider versions, and project nothing.
/// </summary>
public sealed partial class ProviderProjector(IProviderProjection projection, IImmutableContentStore content)
    : IProjector,
      IProjectorHandler<ProviderRecorded>, IProjectorHandler<ProviderRevised>,
      IProjectorHandler<ProviderChangeAccepted>, IProjectorHandler<ProviderChangeCanceled>
{
    /// <inheritdoc />
    public async ValueTask<Result> HandleAsync(IProjectorContext<ProviderRecorded> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, await ReadAsync(ev.TenantId, ev.ContentContent, ct).ConfigureAwait(false), ct)
            .ConfigureAwait(false);
        return Result.Success;
    }

    /// <inheritdoc />
    public async ValueTask<Result> HandleAsync(IProjectorContext<ProviderRevised> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, await ReadAsync(ev.TenantId, ev.ContentContent, ct).ConfigureAwait(false), ct)
            .ConfigureAwait(false);
        return Result.Success;
    }

    /// <inheritdoc />
    public ValueTask<Result> HandleAsync(IProjectorContext<ProviderChangeAccepted> context, CancellationToken ct) =>
        ValueTask.FromResult(Result.Success);

    /// <inheritdoc />
    public ValueTask<Result> HandleAsync(IProjectorContext<ProviderChangeCanceled> context, CancellationToken ct) =>
        ValueTask.FromResult(Result.Success);

    async ValueTask<ProviderContent> ReadAsync(Uuid tenantId, Badger.Features.Proofs.Models.ImmutableContentRef reference,
        CancellationToken ct)
    {
        var bytes = await content.ReadVerifiedAsync(tenantId.ToString(), reference, ct).ConfigureAwait(false);
        return System.Text.Json.JsonSerializer.Deserialize(bytes.Span, ComplianceCoreJsonContext.Default.ProviderContent)
            ?? throw new ImmutableContentIntegrityException("The provider content is empty.");
    }
}

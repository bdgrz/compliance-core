using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Readers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.TechnologyInventory.Processes;

/// <summary>Serves location and process reads only once the projection has caught up.</summary>
public sealed class InventoryRegisterReadConsistency(IInventoryRegisterReader directory,
    IAggregateReader reader, IDomainEventReader events)
{
    public async ValueTask<Result<LocationView>> GetLocationAsync(Uuid tenantId, Uuid id,
        long? minimumRevision, CancellationToken ct)
    {
        var source = await reader.HydrateAsync(new Location(tenantId, id), ct)
            .ConfigureAwait(false);
        return await ServeAsync("location", source.Revision, minimumRevision,
            async () => await directory.GetLocationAsync(tenantId, id, ct)
                .ConfigureAwait(false) is { } view && view.TenantId == tenantId &&
                view.LocationId == id
                ? (view, view.Revision)
                : default).ConfigureAwait(false);
    }

    public async ValueTask<Result<OperationalProcessView>> GetOperationalProcessAsync(
        Uuid tenantId, Uuid id, long? minimumRevision, CancellationToken ct)
    {
        var source = await reader.HydrateAsync(new OperationalProcess(tenantId, id), ct)
            .ConfigureAwait(false);
        return await ServeAsync("operational process", source.Revision, minimumRevision,
            async () => await directory.GetOperationalProcessAsync(tenantId, id, ct)
                .ConfigureAwait(false) is { } view && view.TenantId == tenantId &&
                view.OperationalProcessId == id
                ? (view, view.Revision)
                : default).ConfigureAwait(false);
    }

    /// <summary>Checks the source area cursor before returning even an empty list.</summary>
    public async ValueTask<Result> EnsureListCaughtUpAsync(Uuid tenantId, CancellationToken ct)
    {
        var checkpoint = await directory.LoadCheckpointAsync(tenantId, ct)
            .ConfigureAwait(false);
        await using var pending = events.ReadAsync(InventoryRegisters.TenantPattern(tenantId),
            checkpoint.Cursor, ct).GetAsyncEnumerator(ct);
        return await pending.MoveNextAsync().ConfigureAwait(false)
            ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The inventory register projection has not reached the source.",
                isTransient: true))
            : Result.Success;
    }

    static async ValueTask<Result<TView>> ServeAsync<TView>(string noun, long sourceRevision,
        long? minimumRevision, Func<ValueTask<(TView? View, long Revision)>> load)
        where TView : class
    {
        if (minimumRevision is < 1)
            return Result<TView>.Failure(new RequestError(RequestErrorKind.Validation,
                $"The minimum {noun} revision must be positive."));
        if (sourceRevision < 1)
            return Result<TView>.Failure(new RequestError(RequestErrorKind.NotFound,
                $"The {noun} was not found."));
        var (view, revision) = await load().ConfigureAwait(false);
        if (view is not null && revision >= sourceRevision &&
            (minimumRevision is null || revision >= minimumRevision))
            return Result<TView>.Success(view);
        return Result<TView>.Failure(new RequestError(RequestErrorKind.Conflict,
            minimumRevision is { } minimum && sourceRevision < minimum
                ? $"The {noun} source has not reached revision {minimum}."
                : $"The {noun} projection has not reached the requested revision.",
            isTransient: true));
    }
}

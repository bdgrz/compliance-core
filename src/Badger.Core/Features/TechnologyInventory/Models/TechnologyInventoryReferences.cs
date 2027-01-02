using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.TechnologyInventory.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Applications.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NamedRecords.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.TechnologyInventory.Models;

/// <summary>Resolves cross-record references from the authoritative event-sourced records.</summary>
public sealed class TechnologyInventoryReferences(IAggregateReader reader,
    IApplicationInventoryActivity applications, IApplicationDirectoryReader instances,
    IImmutableContentStore content)
    : ITechnologyInventoryActivity
{
    public async ValueTask<RequestError?> ValidateOwnerAsync(Uuid tenantId, Uuid personId,
        CancellationToken ct) =>
        personId == Uuid.Empty ||
        (await reader.HydrateAsync(new Person(tenantId, personId), ct).ConfigureAwait(false))
        .IsCreated
            ? null
            : new RequestError(RequestErrorKind.Validation,
                "The owner must be a recorded workforce person in this tenant.");

    /// <summary>Requires a declared <c>cloud_account</c> system instance in this tenant.</summary>
    public async ValueTask<RequestError?> ValidateCloudAccountAsync(Uuid tenantId,
        Uuid? systemInstanceId, CancellationToken ct)
    {
        if (systemInstanceId is not { } id || id == Uuid.Empty)
            return null;
        var state = await applications.GetInstanceStateAsync(tenantId, id, ct)
            .ConfigureAwait(false);
        if (state == SystemInstanceReferenceState.Pending)
            return new RequestError(RequestErrorKind.Conflict,
                "The system instance has not finished projecting. Retry the command.",
                isTransient: true);
        var instance = state == SystemInstanceReferenceState.Declared
            ? await instances.GetInstanceAsync(tenantId, id, ct).ConfigureAwait(false)
            : null;
        return instance is { Kind: TechnologyInventoryRules.CloudAccount }
            ? null
            : new RequestError(RequestErrorKind.Validation,
                "A component's cloud account reference requires a declared cloud_account system instance in this tenant.");
    }

    /// <summary>Resolves a flow's endpoints and assets, returning the highest carried classification.</summary>
    public async ValueTask<Result<string>> ResolveFlowAsync(Uuid tenantId,
        string? sourceType, Uuid sourceId, string? destinationType, Uuid? destinationId,
        IReadOnlyList<Uuid>? assetIds, CancellationToken ct)
    {
        switch (sourceType?.Trim())
        {
            case TechnologyInventoryRules.ComponentReference:
                if ((await ActiveComponentAsync(tenantId, sourceId, ct).ConfigureAwait(false))
                    is null)
                    return Invalid("The flow source must be an active component in this tenant.");
                break;
            case TechnologyInventoryRules.SystemInstanceReference:
                var state = await applications.GetInstanceStateAsync(tenantId, sourceId, ct)
                    .ConfigureAwait(false);
                if (state == SystemInstanceReferenceState.Pending)
                    return Result<string>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The source system instance has not finished projecting. Retry the command.",
                        isTransient: true));
                if (state != SystemInstanceReferenceState.Declared)
                    return Invalid("The flow source must be a declared system instance in this tenant.");
                break;
        }
        if (destinationType?.Trim() == TechnologyInventoryRules.ComponentReference &&
            destinationId is { } destination &&
            (await ActiveComponentAsync(tenantId, destination, ct).ConfigureAwait(false))
            ?.Category != TechnologyInventoryRules.DataStore)
            return Invalid("The flow destination must be an active data_store component in this tenant.");
        var classification = "public";
        foreach (var assetId in (assetIds ?? []).Distinct())
        {
            var asset = await reader.HydrateAsync(new InformationAsset(tenantId, assetId), ct)
                .ConfigureAwait(false);
            if (asset.Content is not { Lifecycle: TechnologyInventoryRules.Active } content)
                return Invalid("Every carried information asset must be active in this tenant.");
            if (TechnologyInventoryRules.Rank(content.Classification) >
                TechnologyInventoryRules.Rank(classification))
                classification = content.Classification;
        }
        return Result<string>.Success(classification);
    }

    /// <summary>
    ///     Requires an applicable waiver when a flow version carries information whose encryption it lacks. A missing
    ///     reference is refused by the flow's own content rule.
    /// </summary>
    public async ValueTask<RequestError?> ValidateEncryptionExceptionAsync(Uuid tenantId, Uuid dataFlowId,
        long revision, string classification, bool encrypted, string? exceptionReference, DateTimeOffset at,
        CancellationToken ct) =>
        encrypted || string.IsNullOrWhiteSpace(exceptionReference) ||
        !TechnologyInventoryRules.RequiresEncryption(classification) ||
        await DataFlowEncryptionWaiver.AppliesAsync(reader, tenantId, dataFlowId, revision, exceptionReference, at, ct)
            .ConfigureAwait(false)
            ? null
            : new RequestError(RequestErrorKind.Validation,
                "The exception reference must be an approved, unexpired data_flow_encryption waiver for this exact data flow revision.");

    /// <summary>Checks that a governed boundary scope subject is an active inventory record.</summary>
    public async ValueTask<bool> IsActiveAsync(Uuid tenantId, string subjectType, Uuid id,
        CancellationToken ct = default) => subjectType switch
        {
            "component" => (await ActiveComponentAsync(tenantId, id, ct).ConfigureAwait(false))
                is not null,
            "information" => (await reader.HydrateAsync(new InformationAsset(tenantId, id), ct)
                .ConfigureAwait(false)).Content is { Lifecycle: TechnologyInventoryRules.Active },
            "location" => await IsActiveRecordAsync(
                (await reader.HydrateAsync(new Location(tenantId, id), ct).ConfigureAwait(false)).Current,
                tenantId, LocationNames.ReadName, ct).ConfigureAwait(false),
            "process" => await IsActiveRecordAsync(
                (await reader.HydrateAsync(new OperationalProcess(tenantId, id), ct).ConfigureAwait(false)).Current,
                tenantId, OperationalProcessNames.ReadName, ct).ConfigureAwait(false),
            "data_flow" => (await reader.HydrateAsync(new DataFlow(tenantId, id), ct)
                .ConfigureAwait(false)).Content is { Lifecycle: TechnologyInventoryRules.Active },
            _ => false,
        };

    async ValueTask<bool> IsActiveRecordAsync(NamedRecord.AppliedRecord? current, Uuid tenantId,
        Func<ReadOnlyMemory<byte>, NamedContentName> readName, CancellationToken ct) =>
        current is not null && readName(await content.ReadVerifiedAsync(tenantId.ToString(), current.Content, ct)
            .ConfigureAwait(false)).Lifecycle == TechnologyInventoryRules.Active;

    async ValueTask<TechnologyComponentContent?> ActiveComponentAsync(Uuid tenantId, Uuid id,
        CancellationToken ct) =>
        (await reader.HydrateAsync(new TechnologyComponent(tenantId, id), ct)
            .ConfigureAwait(false)).Content is { Lifecycle: TechnologyInventoryRules.Active } content
            ? content
            : null;

    static Result<string> Invalid(string message) =>
        Result<string>.Failure(new RequestError(RequestErrorKind.Validation, message));
}

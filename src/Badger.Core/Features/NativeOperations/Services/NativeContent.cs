using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Workforce.Models;
namespace Badger.Features.NativeOperations.Services;

/// <summary>
/// Writes, reads and freezes the immutable content that native facts and first responses reference; the realm is
/// the tenant. Every value is the complete typed structure, so no list is capped by an event size, and a frozen
/// response replays exactly after the owner changed.
/// </summary>
public static class NativeContent
{
    /// <summary>The content realm of a tenant.</summary>
    public static string Realm(Uuid tenantId) => tenantId.ToString();

    /// <summary>Publishes the value as immutable JSON content under a fresh content id.</summary>
    public static Task<ImmutableContentRef> WriteAsync<T>(IImmutableContentStore content, Uuid tenantId, string schema,
        T value, CancellationToken ct = default) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(content);
        return content.WriteJsonAsync(Realm(tenantId), Uuid.CreateVersion4(), schema, value, ct);
    }

    /// <summary>Reads verified immutable JSON content.</summary>
    public static Task<T> ReadAsync<T>(IImmutableContentStore content, Uuid tenantId, ImmutableContentRef reference,
        CancellationToken ct = default) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(content);
        return content.ReadJsonAsync<T>(Realm(tenantId), reference, ct);
    }

    /// <summary>Freezes a typed 200 response: the body content, the mutation result wrapping it and the descriptor.</summary>
    public static async Task<(FirstResponseDescriptor Response, ImmutableContentRef Result)> FreezeAsync<T>(
        IImmutableContentStore content, Uuid tenantId, string schema, T value, CancellationToken ct = default)
        where T : notnull
    {
        var body = await WriteAsync(content, tenantId, schema, value, ct).ConfigureAwait(false);
        var result = await content.WriteJsonAsync(Realm(tenantId), Uuid.CreateVersion4(), "mutation-result-content.v1",
            new MutationResultContent(schema, new StandardResponseBody(body)), ct).ConfigureAwait(false);
        return (new FirstResponseDescriptor(200, ImmutableContentStoreExtensions.JsonMediaType, schema,
            new StandardResponseBody(body)), result);
    }

    /// <summary>Freezes the 200 response of an operation that returns no value.</summary>
    public static Task<(FirstResponseDescriptor Response, ImmutableContentRef Result)> FreezeUnitAsync(
        IImmutableContentStore content, Uuid tenantId, CancellationToken ct = default) =>
        FreezeAsync(content, tenantId, UnitResult.Schema, new UnitResult(), ct);

    /// <summary>The typed value of an accepted or replayed 200 admission, read from its frozen first response.</summary>
    public static async Task<Result<T>> ResponseAsync<T>(IImmutableContentStore content, Uuid tenantId,
        Result<AcceptedAppendResult> outcome, CancellationToken ct = default) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!outcome.IsSuccess)
            return Result<T>.Failure(outcome.Error!);
        var descriptor = DescriptorOf(outcome.Value);
        if (descriptor is null)
            return Result<T>.Failure(AcceptedAppendResult.ConflictError);
        if (descriptor.Body is not StandardResponseBody body)
            throw new InvalidOperationException("A native 200 response is standard content.");
        return Result<T>.Success(await ReadAsync<T>(content, tenantId, body.Content, ct).ConfigureAwait(false));
    }

    /// <summary>The outcome of an accepted or replayed admission whose declared result is Unit.</summary>
    public static Result UnitOutcome(Result<AcceptedAppendResult> outcome)
    {
        if (!outcome.IsSuccess)
            return Result.Failure(outcome.Error!);
        return DescriptorOf(outcome.Value) is null ? Result.Failure(AcceptedAppendResult.ConflictError) : Result.Success;
    }

    static FirstResponseDescriptor? DescriptorOf(AcceptedAppendResult? accepted) => accepted switch
    {
        AcceptedAppendResult.Committed committed => committed.Response,
        AcceptedAppendResult.Replayed replayed => replayed.Response,
        _ => null,
    };
}

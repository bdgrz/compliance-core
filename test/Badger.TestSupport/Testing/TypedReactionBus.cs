using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
using Badger.Tests;

namespace Badger.Tests.Testing;

/// <summary>Records typed reaction requests and supplies deterministic responses in direct reactor tests.</summary>
sealed class TypedReactionBus : IRequestBus
{
#pragma warning disable IDE0028 // ConditionalWeakTable cannot take a collection expression.
    static readonly ConditionalWeakTable<ReactorScenario, TypedReactionBus> Buses = new();
#pragma warning restore IDE0028

    readonly List<IRequestBase> _sent = [];
    readonly Dictionary<Type, RequestError> _failures = [];

    /// <summary>The bus a directly constructed reactor uses in a scenario test.</summary>
    public static IRequestBus For(ReactorScenario scenario) => Buses.GetValue(scenario, static _ => new TypedReactionBus());

    /// <summary>Scripts a failure for every later <typeparamref name="TRequest"/>.</summary>
    public static void FailWith<TRequest>(ReactorScenario scenario, RequestError error) =>
        ((TypedReactionBus)For(scenario))._failures[typeof(TRequest)] = error;

    /// <summary>Clears the scripted failure for <typeparamref name="TRequest"/>.</summary>
    public static void Succeed<TRequest>(ReactorScenario scenario) =>
        ((TypedReactionBus)For(scenario))._failures.Remove(typeof(TRequest));

    /// <summary>Every command the reactor sent, in order.</summary>
    public static IReadOnlyList<IRequestBase> Sent(ReactorScenario scenario) =>
        ((TypedReactionBus)For(scenario))._sent.ToArray();

    public RequestDispatchContext CreateContext(ClaimsPrincipal actor, RequestMetadata? metadata = null) =>
        new(actor, metadata: metadata);

    public ValueTask<Result> AuthorizeAsync(IRequestBase request, RequestDispatchContext context,
        CancellationToken ct = default) => ValueTask.FromResult(Result.Success);

    public ValueTask<Result> DispatchAsync(IRequest request, RequestDispatchContext context,
        CancellationToken ct = default)
    {
        _sent.Add(request);
        return ValueTask.FromResult(_failures.TryGetValue(request.GetType(), out var error)
            ? Result.Failure(error)
            : Result.Success);
    }

    public ValueTask<Result<TOut>> DispatchAsync<TOut>(IRequest<TOut> request,
        RequestDispatchContext context, CancellationToken ct = default)
    {
        _sent.Add(request);
        if (_failures.TryGetValue(request.GetType(), out var error))
            return ValueTask.FromResult(Result<TOut>.Failure(error));
        if (typeof(TOut) == typeof(UnitResult))
            return ValueTask.FromResult(Result<TOut>.Success((TOut)(object)new UnitResult()));
        if (typeof(TOut) == typeof(AdministratorTransitionResponse))
            return ValueTask.FromResult(Result<TOut>.Success((TOut)(object)new AdministratorTransitionResponse(
                Uuid.CreateVersion4(), AdministratorTransitionResponseState.Completed, null, DateTimeOffset.UnixEpoch)));
        throw new NotSupportedException($"No scripted response for {typeof(TOut).Name}.");
    }

    public IAsyncEnumerable<TOut> DispatchStreamAsync<TOut>(IStreamRequest<TOut> request,
        RequestDispatchContext context, CancellationToken ct = default) => Empty<TOut>();

    static async IAsyncEnumerable<T> Empty<T>()
    {
        await Task.CompletedTask;
        yield break;
    }

    /// <summary>The recording wrapper a typed command takes in scenarios that inspect the request list.</summary>
    public sealed record TypedRequest([property: JsonIgnore] IRequestBase Request) : IRequest;
}

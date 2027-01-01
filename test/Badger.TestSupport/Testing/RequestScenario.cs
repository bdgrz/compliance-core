using System.Runtime.CompilerServices;
using System.Security.Claims;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Testing;

/// <summary>Provides fluent expectations around a request dispatched through the application's real request bus.</summary>
public sealed class RequestScenario
{
    readonly IServiceProvider _services;
    ClaimsPrincipal _actor = RequestActor.Anonymous;
    RequestMetadata? _metadata;

    RequestScenario(IServiceProvider services) => _services = services;

    public static RequestScenario For(IServiceProvider services) => new(services);

    public RequestScenario GivenActor(ClaimsPrincipal actor)
    {
        _actor = actor;
        return this;
    }

    public RequestScenario GivenMetadata(RequestMetadata metadata)
    {
        _metadata = metadata;
        return this;
    }

    public RequestCall<Result> When(IUnaryRequest request, CancellationToken cancellationToken = default) =>
        new(_services, _actor, request,
            static (bus, input, context, ct) => bus.DispatchAsync((IRequest)input, context, ct),
            static result => result.IsSuccess,
            static result => result.Error,
            static _ => null, _metadata, cancellationToken);

    public RequestExpectations<TOut> When<TOut>(IRequest<TOut> request, CancellationToken cancellationToken = default) =>
        new(new RequestCall<Result<TOut>>(_services, _actor, request,
            static (bus, input, context, ct) => bus.DispatchAsync((IRequest<TOut>)input, context, ct),
            static result => result.IsSuccess,
            static result => result.Error,
            static result => result.IsSuccess ? result.Value : null, _metadata, cancellationToken));
}

/// <summary>Fluent assertions around a typed request result.</summary>
public sealed class RequestExpectations<TOut>(RequestCall<Result<TOut>> call)
{
    public RequestExpectations<TOut> ExpectAuthorized()
    {
        call.ExpectAuthorized();
        return this;
    }

    public RequestExpectations<TOut> ExpectDenied(RequestErrorKind kind)
    {
        call.ExpectDenied(kind);
        return this;
    }

    public RequestExpectations<TOut> ExpectDenied(RequestError error)
    {
        call.ExpectDenied(error);
        return this;
    }

    public RequestExpectations<TOut> ExpectHandled()
    {
        call.ExpectHandled();
        return this;
    }

    public RequestExpectations<TOut> ExpectNotHandled()
    {
        call.ExpectNotHandled();
        return this;
    }

    public RequestExpectations<TOut> ExpectGuardPassed<TGuard>()
    {
        call.ExpectGuardPassed<TGuard>();
        return this;
    }

    public RequestExpectations<TOut> ExpectGuardFailed<TGuard>(RequestErrorKind kind)
    {
        call.ExpectGuardFailed<TGuard>(kind);
        return this;
    }

    public RequestExpectations<TOut> ExpectSuccess()
    {
        call.ExpectSuccess();
        return this;
    }

    public RequestExpectations<TOut> ExpectSuccess(TOut expectedValue)
    {
        call.ExpectSuccess(expectedValue);
        return this;
    }

    public RequestExpectations<TOut> ExpectFailure()
    {
        call.ExpectFailure();
        return this;
    }

    public RequestExpectations<TOut> ExpectFailure(RequestErrorKind kind)
    {
        call.ExpectFailure(kind);
        return this;
    }

    public RequestExpectations<TOut> ExpectFailure(string kind)
    {
        call.ExpectFailure(kind);
        return this;
    }

    public TaskAwaiter<Result<TOut>> GetAwaiter() => call.GetAwaiter();
}

/// <summary>Defers a request until awaited, then checks expectations against the resulting Portia outcome.</summary>
public sealed class RequestCall<TResult>
{
    readonly IServiceProvider _services;
    readonly ClaimsPrincipal _actor;
    readonly IRequestBase _request;
    readonly RequestMetadata? _metadata;
    readonly CancellationToken _cancellationToken;
    readonly Func<IRequestBus, IRequestBase, RequestDispatchContext, CancellationToken, ValueTask<TResult>> _dispatch;
    readonly Func<TResult, bool> _isSuccess;
    readonly Func<TResult, RequestError?> _error;
    readonly Func<TResult, object?> _value;
    readonly List<Action<TResult>> _expectations = [];
    Task<TResult>? _run;

    internal RequestCall(IServiceProvider services, ClaimsPrincipal actor, IRequestBase request,
        Func<IRequestBus, IRequestBase, RequestDispatchContext, CancellationToken, ValueTask<TResult>> dispatch,
        Func<TResult, bool> isSuccess, Func<TResult, RequestError?> error, Func<TResult, object?> value,
        RequestMetadata? metadata, CancellationToken cancellationToken)
    {
        _services = services;
        _actor = actor;
        _request = request;
        _dispatch = dispatch;
        _isSuccess = isSuccess;
        _error = error;
        _value = value;
        _metadata = metadata;
        _cancellationToken = cancellationToken;
    }

    public RequestCall<TResult> ExpectAuthorized() => Expect(result =>
        Ensure(_error(result)?.Kind is not (RequestErrorKind.Unauthorized or RequestErrorKind.Forbidden),
            "Expected the request to be authorized."));

    public RequestCall<TResult> ExpectDenied(RequestErrorKind kind) => Expect(result =>
        Ensure(_error(result)?.Kind == kind, $"Expected denial {kind}, received {_error(result)?.Kind.ToString() ?? "success"}."));

    public RequestCall<TResult> ExpectDenied(RequestError error) => Expect(result =>
        Ensure(Equals(_error(result), error), "Expected the request to be denied with the specified error."));

    public RequestCall<TResult> ExpectHandled() => Expect(_ => { });

    public RequestCall<TResult> ExpectNotHandled() => Expect(result =>
        Ensure(_error(result) is not null, "Expected the request not to reach a handler."));

    public RequestCall<TResult> ExpectGuardPassed<TGuard>() => Expect(result =>
        Ensure(_isSuccess(result) || _error(result)?.Kind != RequestErrorKind.Conflict,
            $"Expected guard {typeof(TGuard).Name} to pass."));

    public RequestCall<TResult> ExpectGuardFailed<TGuard>(RequestErrorKind kind) => Expect(result =>
        Ensure(_error(result)?.Kind == kind, $"Expected guard {typeof(TGuard).Name} to fail with {kind}."));

    public RequestCall<TResult> ExpectSuccess() => Expect(result =>
        Ensure(_isSuccess(result), $"Expected success, received {_error(result)?.Kind.ToString() ?? "failure"}."));

    public RequestCall<TResult> ExpectSuccess<TValue>(TValue expectedValue) => Expect(result =>
    {
        Ensure(_isSuccess(result), $"Expected success, received {_error(result)?.Kind.ToString() ?? "failure"}.");
        Ensure(EqualityComparer<TValue>.Default.Equals(expectedValue, (TValue?)_value(result)!),
            "The successful request returned a different value than expected.");
    });

    public RequestCall<TResult> ExpectFailure() => Expect(result =>
        Ensure(!_isSuccess(result), "Expected the request to fail."));

    public RequestCall<TResult> ExpectFailure(RequestErrorKind kind) => Expect(result =>
        Ensure(_error(result)?.Kind == kind,
            $"Expected failure {kind}, received {_error(result)?.Kind.ToString() ?? "success"}."));

    public RequestCall<TResult> ExpectFailure(string kind) => Expect(result =>
        Ensure(string.Equals(_error(result)?.Kind.ToString(), kind, StringComparison.Ordinal),
            $"Expected failure {kind}, received {_error(result)?.Kind.ToString() ?? "success"}."));

    public TaskAwaiter<TResult> GetAwaiter() => RunAsync().GetAwaiter();

    RequestCall<TResult> Expect(Action<TResult> expectation)
    {
        _expectations.Add(expectation);
        return this;
    }

    async Task<TResult> RunAsync()
    {
        _run ??= DispatchAsync();
        var result = await _run.ConfigureAwait(false);
        foreach (var expectation in _expectations)
            expectation(result);
        return result;
    }

    async Task<TResult> DispatchAsync()
    {
        await using var scope = _services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var context = bus.CreateContext(_actor, _metadata);
        return await _dispatch(bus, _request, context, _cancellationToken).ConfigureAwait(false);
    }

    static void Ensure(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}

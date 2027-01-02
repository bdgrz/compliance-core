using System.Security.Claims;
using Cntryl.Portia;
namespace Badger.Features.UserIdentities.Services;

/// <summary>Attributes one execution to the caller identity that authorized it.</summary>
/// <remarks>A caller can prove a session and a provider together, while a fact records exactly one actor.</remarks>
sealed class SelectedActorContext(IExecutionContext inner, ClaimsIdentity identity) : IExecutionContext
{
    /// <inheritdoc />
    public ClaimsPrincipal Actor => new(identity.Clone());

    /// <inheritdoc />
    public Uuid ExecutionId => inner.ExecutionId;

    /// <inheritdoc />
    public Uuid CorrelationId => inner.CorrelationId;

    /// <inheritdoc />
    public Uuid CauseId => inner.CauseId;

    /// <inheritdoc />
    public DateTimeOffset StartedAt => inner.StartedAt;

    /// <summary>Attributes the execution to the caller's session, when several identities are present.</summary>
    public static IExecutionContext ForSession(IExecutionContext context) =>
        context.Actor is var actor && actor.Identities.Count(static identity => identity.IsAuthenticated) > 1 &&
        VerifiedIdentity.TryGetSession(actor, out var identity, out _)
            ? new SelectedActorContext(context, identity)
            : context;

    /// <summary>Attributes the execution to the caller's provider identity when several identities are present.</summary>
    public static IExecutionContext ForProvider(IExecutionContext context) =>
        context.Actor is var actor && actor.Identities.Count(static identity => identity.IsAuthenticated) > 1 &&
        VerifiedIdentity.TryGetProvider(actor, out var identity, out _, out _)
            ? new SelectedActorContext(context, identity)
            : context;
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Authorizers;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>Disables one tenant identity-provider connection with personal administrator attribution.</summary>
public sealed class DisableTenantIdentityProviderHandler(NativeOperationExecutor operations,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<DisableTenantIdentityProvider>
{
    const string CommandKind = nameof(DisableTenantIdentityProvider);

    public async ValueTask<Result> HandleAsync(IRequestContext<DisableTenantIdentityProvider> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!TenantIdentityProviderCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Disabling a tenant identity provider requires a personal administrator actor."));
        if (request.CommandId == Uuid.Empty || request.TenantId == Uuid.Empty || request.ProviderConnectionId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A command id, tenant and provider connection are required."));

        var now = clock.GetUtcNow();
        var rationale = request.Rationale?.Trim() ?? string.Empty;
        var provenance = TenantIdentityProviderOperations.Provenance(request.TenantId, request.ProviderConnectionId,
            request.CommandId, CommandKind, ActorReference.ForMember(actorMemberId, actorDisplay),
            request.ExpectedRevision, AuthoredIntentDigest.Compute(request with { Rationale = rationale }), now);
        return await TenantIdentityProviderOperations.AdmitAsync(operations, content, context, provenance,
            request.TenantId, request.ProviderConnectionId,
            (TenantIdentityProvider provider) => provider.PrepareDisable(request.ExpectedRevision, rationale, actorMemberId, actorDisplay, now),
            (TenantIdentityProvider provider, ImmutableContentRef frozen) => provider.Disable(provenance, frozen, request.ExpectedRevision, rationale,
                actorMemberId, actorDisplay, now), ct).ConfigureAwait(false);
    }
}

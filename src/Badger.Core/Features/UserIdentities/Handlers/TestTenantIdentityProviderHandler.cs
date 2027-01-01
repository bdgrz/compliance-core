using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Authorizers;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Persists a revision-fenced request for the provider-test worker. The logical identity is derived from the
///     connection and the exact test key, so an exact retry replays the original request even after the test finished.
/// </summary>
public sealed class TestTenantIdentityProviderHandler(NativeOperationExecutor operations,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<TestTenantIdentityProvider>
{
    const string CommandKind = nameof(TestTenantIdentityProvider);

    public async ValueTask<Result> HandleAsync(IRequestContext<TestTenantIdentityProvider> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!TenantIdentityProviderCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Testing a tenant identity provider requires a personal HTTP actor."));
        if (request.TenantId == Uuid.Empty || request.ProviderConnectionId == Uuid.Empty ||
            string.IsNullOrEmpty(request.TestKey))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A tenant, provider connection and test key are required."));

        var now = clock.GetUtcNow();
        var logicalId = TestTenantIdentityProvider.TestId(request.ProviderConnectionId, request.TestKey);
        var provenance = TenantIdentityProviderOperations.Provenance(request.TenantId, request.ProviderConnectionId,
            logicalId, CommandKind, ActorReference.ForMember(actorMemberId, actorDisplay), request.ExpectedRevision,
            AuthoredIntentDigest.Compute(request), now);
        return await TenantIdentityProviderOperations.AdmitAsync(operations, content, context, provenance,
            request.TenantId, request.ProviderConnectionId,
            (TenantIdentityProvider provider) => provider.PrepareRequestTest(request.ExpectedRevision, request.TestKey, actorMemberId,
                actorDisplay, now),
            (TenantIdentityProvider provider, ImmutableContentRef frozen) => provider.RequestTest(provenance, frozen, request.ExpectedRevision, request.TestKey,
                actorMemberId, actorDisplay, now), ct).ConfigureAwait(false);
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Content.Persistence;
using Badger.Features.Proofs.Models;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Tenants.Services;

/// <summary>Admits platform lifecycle decisions before immutable preparation and replays their original Unit outcome.</summary>
public sealed class TenantLifecycleOperations(NativeOperationExecutor operations, IImmutableContentStore content,
    TimeProvider clock)
{
    public async ValueTask<Result> ExecuteAsync<T>(IRequestContext<T> context, Uuid tenantId, Uuid commandId,
        string kind, string reason, long? expectedRevision, CancellationToken ct) where T : IRequestBase
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId) || RequestActor.IsSystem(context.Actor))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden, "A lifecycle decision requires a personal platform operator."));
        if (tenantId == Uuid.Empty || commandId == Uuid.Empty || expectedRevision is < 0)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A lifecycle decision requires its stable owner and command identity."));
        try
        {
            var owner = new Tenant(tenantId);
            var operation = OwnerProvenance.For(owner, commandId, kind,
                ActorReference.ForPlatformOperator(userId, UserIdentityClaims.BdgrzDisplay(context.Actor, userId)),
                "lifecycle", expectedRevision is { } expected ? (ulong)expected : null,
                AuthoredIntentDigest.Compute(context.Request), clock.GetUtcNow());
            ImmutableContentRef? result = null;
            var accepted = await operations.ExecuteAsync(new NativeOperation<Tenant>(AcceptedOperationBinding.Of(operation),
                () => new Tenant(tenantId, commandId), tenant => tenant.Acceptance,
                async (tenant, token) =>
                {
                    var valid = tenant.PrepareLifecycle(kind, reason, expectedRevision);
                    if (!valid.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(valid.Error!);
                    var response = await UnitResponses.FreezeAsync(content, owner.Stream.Realm, token).ConfigureAwait(false);
                    result = await content.WriteJsonAsync(owner.Stream.Realm, Uuid.CreateVersion4(),
                        "mutation-result-content.v1", new MutationResultContent(UnitResult.Schema, response.Body), token)
                        .ConfigureAwait(false);
                    return Result<FirstResponseDescriptor>.Success(response);
                }, (tenant, response) => tenant.ApplyLifecycle(operation, response, result!, reason)), context, ct)
                .ConfigureAwait(false);
            if (accepted.IsSuccess)
            {
                var response = accepted.Value switch
                {
                    AcceptedAppendResult.Committed done => done.Response,
                    AcceptedAppendResult.Replayed replay => replay.Response,
                    _ => null,
                };
                if (response is not null)
                {
                    if (response.ResultSchema != UnitResult.Schema || response.Body is not StandardResponseBody body)
                        throw new ImmutableContentIntegrityException("The lifecycle original response has another schema.");
                    _ = await content.ReadJsonAsync<UnitResult>(owner.Stream.Realm, body.Content, ct).ConfigureAwait(false);
                }
            }
            return UnitResponses.ToResult(accepted);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The lifecycle original response cannot be verified.", exception is ImmutableContentUnavailableException));
        }
    }
}

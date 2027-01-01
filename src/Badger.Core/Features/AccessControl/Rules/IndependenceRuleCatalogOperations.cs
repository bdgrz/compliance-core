using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Content.Persistence;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Rules;

public sealed class IndependenceRuleCatalogOperations(NativeOperationExecutor operations, IndependenceRuleCatalogReader rules,
    IImmutableContentStore content, TimeProvider clock)
{
    public async ValueTask<Result<IndependenceRuleVersionView>> ReviseAsync(IRequestContext<ReviseIndependenceRules> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty)
            return Failure(RequestErrorKind.Validation, "A rule revision requires its authored command identity.");
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            throw new InvalidOperationException("IndependenceRuleAdministrationAuthorizer must reject this actor.");
        var actor = ActorReference.ForPlatformOperator(userId, UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
        var snapshot = new IndependenceRuleCatalog();
        var operation = OwnerProvenance.For(snapshot, request.CommandId, nameof(ReviseIndependenceRules), actor, snapshot.Id.ToString(),
            unchecked((ulong)request.ExpectedSequence), AuthoredIntentDigest.Compute(request), clock.GetUtcNow()) with
        { FirstOwner = snapshot.Stream };
        IndependenceRuleVersionContent? prepared = null;
        ImmutableContentRef? body = null;
        ImmutableContentRef? result = null;
        var sequence = 0L;
        var position = 0UL;
        try
        {
            var accepted = await operations.ExecuteAsync(new NativeOperation<IndependenceRuleCatalog>(AcceptedOperationBinding.Of(operation),
                () => new IndependenceRuleCatalog(request.CommandId), owner => owner.Acceptance,
                async (owner, token) =>
                {
                    try
                    {
                        var ready = owner.PrepareRevision(request.ExpectedSequence);
                        if (!ready.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(ready.Error!);
                        var current = await rules.ReadAsync(owner, token).ConfigureAwait(false);
                        var pure = current.Rules;
                        var decision = pure.ReviseRules(request.CommandId, request.ExpectedSequence, request.Content, actor, operation.AcceptedAt);
                        if (!decision.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(decision.Error!);
                        prepared = new(owner.Stream, request.CommandId, pure.Sequence, decision.Value, owner.CurrentContent);
                        body = await content.WriteJsonAsync(IndependenceCatalogContent.Realm, Uuid.CreateVersion4(), IndependenceCatalogContent.RuleSchema,
                            prepared, token).ConfigureAwait(false);
                        var frozen = await IndependenceCatalogContent.FreezeResultAsync(content, IndependenceCatalogContent.RuleResultSchema,
                            decision.Value, token).ConfigureAwait(false);
                        result = frozen.Result;
                        sequence = owner.NativeSequence;
                        position = owner.CommittedStreamPosition;
                        return Result<FirstResponseDescriptor>.Success(frozen.Response);
                    }
                    catch (ImmutableContentIntegrityException error)
                    {
                        return Result<FirstResponseDescriptor>.Failure(IndependenceCatalogContent.Failure(error));
                    }
                }, (owner, first) => owner.Append(new IndependenceRulesRevised(IndependenceCatalogContent.Header(prepared!), body!, sequence + 1,
                    operation, first, result!), prepared!, sequence, position)), context, ct).ConfigureAwait(false);
            return await IndependenceCatalogContent.ResponseAsync<IndependenceRuleVersionView>(content, accepted,
                IndependenceCatalogContent.RuleResultSchema, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error) { return Result<IndependenceRuleVersionView>.Failure(IndependenceCatalogContent.Failure(error)); }
    }
    static Result<IndependenceRuleVersionView> Failure(RequestErrorKind kind, string message) =>
        Result<IndependenceRuleVersionView>.Failure(new RequestError(kind, message));
}

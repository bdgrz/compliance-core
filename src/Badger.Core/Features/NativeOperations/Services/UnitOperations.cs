using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.NativeOperations.Services;

/// <summary>
///     Runs a root native admission whose declared result is Unit on an owner that is its own first, affected and
///     revision scope. The retry is resolved from the owner's accepted facts before anything mutable is read, the
///     response is frozen once, and an error the caller names as a terminal no-op maps to success without a fact.
/// </summary>
public static class UnitOperations
{
    /// <summary>
    ///     Runs the operation. <paramref name="owner" /> hydrates a fresh owner selected for a logical id,
    ///     <paramref name="prepare" /> checks guards without raising and <paramref name="apply" /> raises the native fact
    ///     under the provenance and frozen response it is given.
    /// </summary>
    public static async ValueTask<Result> RunAsync<TRequest, TOwner>(NativeOperationExecutor operations,
        IImmutableContentStore content, TimeProvider clock, IRequestContext<TRequest> context, ActorReference? actor,
        Uuid logicalId, string commandKind, string episode, ulong? originalExpectedRevision,
        Func<Uuid, TOwner> owner, Func<TOwner, NativeAcceptance> acceptance, Func<TOwner, Result> prepare,
        Func<TOwner, OperationProvenance, ImmutableContentRef, Result> apply, params RequestError[] terminalNoOps)
        where TRequest : IRequest where TOwner : Aggregate
    {
        ArgumentNullException.ThrowIfNull(operations);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(owner);
        if (actor is null)
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden, "The caller identity is not recognized."));
        if (logicalId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A command id is required."));
        var provenance = OwnerProvenance.For(owner(Uuid.Empty), logicalId, commandKind, actor, episode,
            originalExpectedRevision, AuthoredIntentDigest.Compute(context.Request), clock.GetUtcNow());
        var response = await UnitResponses.FreezeAsync(content, provenance.Owner.Realm).ConfigureAwait(false);
        var accepted = await operations.ExecuteAsync(new NativeOperation<TOwner>(
            AcceptedOperationBinding.Of(provenance), () => owner(logicalId), acceptance,
            current =>
            {
                var prepared = prepare(current);
                return prepared.IsSuccess
                    ? Result<FirstResponseDescriptor>.Success(response)
                    : Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            },
            (TOwner current, ImmutableContentRef frozen) => apply(current, provenance, frozen)), context)
            .ConfigureAwait(false);
        return UnitResponses.ToResult(accepted, terminalNoOps);
    }
}

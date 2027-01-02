using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Rules;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Commands;
namespace Badger.Features.TechnologyInventory.Handlers;

/// <summary>
///     Revises a data flow as the native fact of its own logical operation. <c>CommandId</c> is the logical identity,
///     so an exact retry replays the original answer after any later revision, and the same identity with a different
///     actor, intent or expected revision conflicts. References are inspected only for a new operation.
/// </summary>
public sealed class ReviseDataFlowHandler(NativeOperationExecutor operations, IAggregateReader reader,
    TechnologyInventoryReferences references, IImmutableContentStore contentStore, TimeProvider clock)
    : IRequestHandler<ReviseDataFlow>
{
    const string CommandKind = "ReviseDataFlow";

    public async ValueTask<Result> HandleAsync(IRequestContext<ReviseDataFlow> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.DataFlowId == Uuid.Empty || request.TenantId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A command id, data flow identity and tenant are required."));
        var actor = TechnologyInventoryActor.From(context);
        var provenance = InventoryOperations.Provenance(new DataFlow(request.TenantId, request.DataFlowId).Stream,
            request.CommandId, CommandKind, actor, request.ExpectedRevision, AuthoredIntentDigest.Compute(request),
            clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var decision = (await reader.HydrateAsync(new DataFlow(request.TenantId, request.DataFlowId, request.CommandId), ct)
            .ConfigureAwait(false)).Acceptance.Decide(binding);
        var classification = Result<string>.Success(string.Empty);
        if (decision == NativeAcceptanceDecision.None)
        {
            var error = await references.ValidateOwnerAsync(request.TenantId, request.OwnerPersonId, ct)
                .ConfigureAwait(false);
            if (error is not null)
                return Result.Failure(error);
            classification = await references.ResolveFlowAsync(request.TenantId, request.SourceType,
                request.SourceId, request.DestinationType, request.DestinationId, request.InformationAssetIds, ct)
                .ConfigureAwait(false);
            if (!classification.IsSuccess)
                return Result.Failure(classification.Error!);
            // An expired waiver must never prevent a flow from being retired.
            if (request.Lifecycle?.Trim() != TechnologyInventoryRules.Retired)
            {
                error = await references.ValidateEncryptionExceptionAsync(request.TenantId, request.DataFlowId,
                    request.ExpectedRevision + 1, classification.Value!,
                    request.EncryptedInTransit && request.EncryptedAtRest, request.ExceptionReference,
                    provenance.AcceptedAt, ct).ConfigureAwait(false);
                if (error is not null)
                    return Result.Failure(error);
            }
        }

        var realm = request.TenantId.ToString();
        Func<DataFlowContent, DataFlowContent> change = _ => new DataFlowContent(request.SourceType, request.SourceId,
                request.DestinationType, request.DestinationId, request.DestinationParty,
                request.InformationAssetIds, request.Purpose, request.EncryptedInTransit,
                request.EncryptedAtRest, request.ExceptionReference, request.EffectiveFrom,
                request.OwnerPersonId, request.Lifecycle!, classification.Value ?? string.Empty);
        var response = await InventoryOperations.FreezeAsync(contentStore, realm, UnitResult.Schema,
            new UnitResult(), ct).ConfigureAwait(false);
        var accepted = await operations.ExecuteAsync(new NativeOperation<DataFlow>(binding,
            () => new DataFlow(request.TenantId, request.DataFlowId, request.CommandId), flow => flow.Acceptance,
            flow =>
            {
                var prepared = flow.PrepareRevise(request.ExpectedRevision, change);
                return prepared.IsSuccess
                    ? Result<FirstResponseDescriptor>.Success(response)
                    : Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            },
            (DataFlow flow, ImmutableContentRef frozen) => flow.Revise(provenance, frozen,
                request.ExpectedRevision, change, actor, provenance.AcceptedAt)), context, ct).ConfigureAwait(false);
        return await InventoryOperations.ReadUnitAsync(contentStore, realm, accepted, ct).ConfigureAwait(false);
    }
}

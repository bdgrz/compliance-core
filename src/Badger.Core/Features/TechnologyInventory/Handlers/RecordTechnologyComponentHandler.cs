using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Rules;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Commands;
namespace Badger.Features.TechnologyInventory.Handlers;

/// <summary>
///     Records a component as the native fact of its own logical operation. The identity in the command is the
///     logical identity, so an exact retry replays the original answer after any later revision, and the same identity
///     with a different actor, kind or intent conflicts. References are inspected only for a new operation.
/// </summary>
public sealed class RecordTechnologyComponentHandler(NativeOperationExecutor operations, IAggregateReader reader,
    TechnologyInventoryReferences references, IImmutableContentStore contentStore, TimeProvider clock)
    : IRequestHandler<RecordTechnologyComponent, TechnologyComponentRegistration>
{
    const string CommandKind = "RecordTechnologyComponent";

    public async ValueTask<Result<TechnologyComponentRegistration>> HandleAsync(IRequestContext<RecordTechnologyComponent> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.ComponentId == Uuid.Empty || request.TenantId == Uuid.Empty)
            return Result<TechnologyComponentRegistration>.Failure(new RequestError(RequestErrorKind.Validation,
                "A component identity and tenant are required."));
        var actor = TechnologyInventoryActor.From(context);
        var provenance = InventoryOperations.Provenance(new TechnologyComponent(request.TenantId, request.ComponentId).Stream,
            request.ComponentId, CommandKind, actor, null, AuthoredIntentDigest.Compute(request), clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var decision = (await reader.HydrateAsync(new TechnologyComponent(request.TenantId, request.ComponentId, request.ComponentId), ct)
            .ConfigureAwait(false)).Acceptance.Decide(binding);
        var content = new TechnologyComponentContent(request.Category, request.Name,
            request.OwnerPersonId, request.EnvironmentReference, request.LocationReference,
            request.SystemInstanceId, request.EndpointCount, request.ManagementSource,
            TechnologyInventoryRules.Active);

        if (decision == NativeAcceptanceDecision.None)
        {
            var error = await references.ValidateOwnerAsync(request.TenantId, request.OwnerPersonId, ct)
                .ConfigureAwait(false) ??
                await references.ValidateCloudAccountAsync(request.TenantId, request.SystemInstanceId, ct)
                    .ConfigureAwait(false);
            if (error is not null)
                return Result<TechnologyComponentRegistration>.Failure(error);
        }
        var realm = request.TenantId.ToString();
        var response = await InventoryOperations.FreezeAsync(contentStore, realm, "technology-component-registration.v1",
            new TechnologyComponentRegistration(request.ComponentId), ct).ConfigureAwait(false);
        var accepted = await operations.ExecuteAsync(new NativeOperation<TechnologyComponent>(binding,
            () => new TechnologyComponent(request.TenantId, request.ComponentId, request.ComponentId), component => component.Acceptance,
            component =>
            {
                var prepared = component.PrepareRecord(content);
                return prepared.IsSuccess
                    ? Result<FirstResponseDescriptor>.Success(response)
                    : Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            },
            (TechnologyComponent component, ImmutableContentRef frozen) => component.Record(provenance, frozen, content, actor,
                provenance.AcceptedAt)), context, ct).ConfigureAwait(false);
        return await InventoryOperations.ReadAsync<TechnologyComponentRegistration>(contentStore, realm, "technology-component-registration.v1", accepted, ct)
            .ConfigureAwait(false);
    }
}

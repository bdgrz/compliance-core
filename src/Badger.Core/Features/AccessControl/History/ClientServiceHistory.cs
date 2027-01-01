using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessControl.History;

/// <summary>Reads complete original service bodies from the exact captured native prefix.</summary>
static class ClientServiceHistory
{
    public static async Task<IReadOnlyList<NonattestServiceView>> ReadAsync(IDomainEventReader events,
        IImmutableContentStore content, ClientServiceIndependence owner, CancellationToken ct)
    {
        var history = await ClientServiceNativeHistory.ReadAsync(events, owner, ct).ConfigureAwait(false);
        var services = new List<NonattestServiceView>(history.Services.Count);
        foreach (var fact in history.Services)
        {
            if (fact.ServiceContent.Schema != IndependenceContent.ServiceSchema)
                throw new ImmutableContentIntegrityException("The service body has another selected schema.");
            var view = await content.ReadJsonAsync<NonattestServiceView>(owner.Stream.Realm, fact.ServiceContent, ct).ConfigureAwait(false);
            if (view.ClientTenantId != owner.TenantId || view.ServiceRecordId != fact.OperationId ||
                view.Actor != fact.Operation.Actor || view.RecordedAt != fact.Operation.AcceptedAt ||
                !IndependenceRecordValidation.ValidService(view.Content) ||
                AuthoredIntentDigest.Compute(new RecordNonattestService(owner.TenantId, fact.OperationId,
                    (long)fact.Operation.OriginalExpectedRevision!.Value, view.Content)) != fact.Operation.AuthoredIntentSha256)
                throw new ImmutableContentIntegrityException("The service body differs from its exact original native request and attribution.");
            var result = await content.ReadJsonAsync<MutationResultContent>(owner.Stream.Realm, fact.OperationResult!, ct).ConfigureAwait(false);
            if (result.Schema != IndependenceContent.ServiceSchema || result.Value is not StandardResponseBody body || body.Content != fact.ServiceContent)
                throw new ImmutableContentIntegrityException("The service result does not freeze its exact original typed body.");
            services.Add(view);
        }
        return Array.AsReadOnly(services.ToArray());
    }
}

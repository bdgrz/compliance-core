using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Reads every retained accepted snapshot of an engagement, oldest first, from its own owner.</summary>
public sealed class GetServiceEngagementAcceptanceHistoryHandler(IAggregateReader reader,
    IImmutableContentStore content, IDomainEventReader events)
    : IRequestHandler<GetServiceEngagementAcceptanceHistory, IReadOnlyList<ServiceEngagementAcceptanceView>>
{
    public async ValueTask<Result<IReadOnlyList<ServiceEngagementAcceptanceView>>> HandleAsync(
        IRequestContext<GetServiceEngagementAcceptanceHistory> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.EngagementId == Uuid.Empty)
            return Result<IReadOnlyList<ServiceEngagementAcceptanceView>>.Success([]);
        var owner = await reader.HydrateAsync(new ServiceEngagementIndependence(request.TenantId, request.EngagementId),
            ct).ConfigureAwait(false);
        var realm = IndependenceContent.Realm(request.TenantId);
        var snapshot = await ServiceEngagementHistory.ReadAsync(events, owner, ct).ConfigureAwait(false);
        var history = new List<ServiceEngagementAcceptanceView>(snapshot.AcceptanceHistory.Count);
        foreach (var result in snapshot.AcceptanceHistory)
            history.Add(await IndependenceContent.ReadResultAsync<ServiceEngagementAcceptanceView>(content, realm,
                result, ct).ConfigureAwait(false));
        return Result<IReadOnlyList<ServiceEngagementAcceptanceView>>.Success(Array.AsReadOnly(history.ToArray()));
    }
}

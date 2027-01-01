using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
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
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Queries;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Reads the complete service history and every materialized preview of a client from their owners. History is
///     never truncated; a preview that is admitted but not yet materialized is not listed until its process ends. The
///     reevaluation and partner lists belong to later owners and are empty here.
/// </summary>
public sealed class GetClientIndependenceHistoryHandler(IAggregateReader reader, IImmutableContentStore content, IDomainEventReader events)
    : IRequestHandler<GetClientIndependenceHistory, IndependenceHistoryView>
{
    public async ValueTask<Result<IndependenceHistoryView>> HandleAsync(
        IRequestContext<GetClientIndependenceHistory> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty)
            return Result<IndependenceHistoryView>.Failure(new RequestError(RequestErrorKind.Validation,
                "Independence history requires its owning client tenant."));
        try
        {
            return await ReadAsync(request, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<IndependenceHistoryView>.Failure(IndependenceCatalogContent.Failure(error));
        }
    }

    async Task<Result<IndependenceHistoryView>> ReadAsync(GetClientIndependenceHistory request, CancellationToken ct)
    {
        var realm = IndependenceContent.Realm(request.TenantId);
        var owner = await reader.HydrateAsync(new ClientServiceIndependence(request.TenantId), ct)
            .ConfigureAwait(false);
        var history = await ClientServiceNativeHistory.ReadAsync(events, owner, ct).ConfigureAwait(false);
        var services = await ClientServiceHistory.ReadAsync(events, content, owner, ct).ConfigureAwait(false);
        var evaluations = new List<IndependenceEvaluationView>(history.Admissions.Count);
        foreach (var admitted in history.Admissions)
        {
            var decision = await reader.HydrateAsync(new ClientIndependenceDecision(request.TenantId,
                admitted.Operation.LogicalId), ct).ConfigureAwait(false);
            if (decision.Evaluated is { } evaluated)
            {
                var source = admitted.Operation;
                var child = evaluated.Operation;
                if (evaluated.Intent != admitted.Intent || child.RootOperationId != source.RootOperationId ||
                    child.CausationEventId != admitted.Metadata.EventId || child.Actor != source.Actor ||
                    child.AuthoredIntentSha256 != source.AuthoredIntentSha256 || child.FirstOwner != owner.Stream ||
                    child.OriginalExpectedRevision != source.OriginalExpectedRevision || child.Episode != source.Episode)
                    throw new ImmutableContentIntegrityException("The preview child does not materialize its exact original client admission.");
                var view = await content.ReadJsonAsync<IndependenceEvaluationView>(realm, evaluated.EvaluationContent, ct)
                    .ConfigureAwait(false);
                var result = await content.ReadJsonAsync<MutationResultContent>(realm, evaluated.OperationResult!, ct).ConfigureAwait(false);
                if (view.ClientTenantId != request.TenantId || view.EvaluationId != source.LogicalId ||
                    view.Actor != source.Actor || view.RecordedAt != source.AcceptedAt || !view.ProductionAcceptanceBlocked ||
                    result.Schema != IndependenceContent.EvaluationSchema || result.Value is not StandardResponseBody response ||
                    response.Content != evaluated.EvaluationContent)
                    throw new ImmutableContentIntegrityException("The preview result differs from its exact original typed body and frozen decision instant.");
                evaluations.Add(view);
            }
        }

        return Result<IndependenceHistoryView>.Success(new IndependenceHistoryView(request.TenantId, (long)owner.Epoch,
            Array.AsReadOnly(evaluations.Select(evaluation => evaluation.EvaluatedRules)
                .DistinctBy(version => version.Version).OrderBy(version => version.Version).ToArray()),
            Array.AsReadOnly(services.ToArray()), Array.AsReadOnly(evaluations.ToArray())));
    }
}

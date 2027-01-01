using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Testing;

/// <summary>Drives a completion review from its committed native root through the production process definition.</summary>
static class RiskActionProcesses
{
    public static async Task<ProcessRecord> RunAsync(IServiceProvider provider, Uuid tenantId, Uuid operationId,
        CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        NativeFactReference? source = null;
        RiskTreatmentActionCompletionReviewAccepted? accepted = null;
        await foreach (var record in services.GetRequiredService<IDomainEventReader>().ReadAsync(
                           EventStreamPattern.ForPattern(tenantId.ToString(), RiskTreatmentAction.Area),
                           EventCursor.Start, ct))
        {
            if (record.Event is not RiskTreatmentActionCompletionReviewAccepted fact ||
                fact.Operation.RootOperationId != operationId)
                continue;
            accepted = fact;
            source = NativeFactReference.Of(record.Stream, fact);
        }
        if (accepted is null || source is null)
            throw new InvalidOperationException("The review was not accepted.");
        var content = services.GetRequiredService<IImmutableContentStore>();
        var intent = await content.ReadJsonAsync<RiskActionCompletionReviewIntent>(tenantId.ToString(),
            accepted.Intent, ct);
        var decision = await content.ReadJsonAsync<RiskActionReviewDecision>(tenantId.ToString(),
            intent.AuthoredReview, ct);
        var cited = await ImmutableSelectionManifests.ReadAsync<ReviewedEvidenceRequest>(content, tenantId.ToString(),
            intent.CompletionEvidence, ct);
        var key = ProcessKey.ForRoot(RiskActionReviewEffects.ProcessName, operationId, source);
        await services.GetRequiredService<IProcessRecordStore>().CreateIfAbsentAsync(ProcessRecord.Start(key, source,
            accepted.Operation.Episode, accepted.Intent,
            cited.Select(item => RiskActionReviewEffects.EvidenceKey(tenantId, decision.ProgramId,
                item.EvidenceRequestId)), DateTimeOffset.UtcNow), ct);
        return await services.GetRequiredService<ProcessDriver>().RunAsync(key, "test-worker",
            new RequestDispatchContext(RequestActor.System), ct);
    }
}

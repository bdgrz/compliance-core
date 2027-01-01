using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Services;
namespace Badger.Tests.Testing;

/// <summary>Starts and drives <c>ApplicationImportExecutionProcess</c> of a sealed plan, as the root reactor and worker do.</summary>
static class ApplicationImportProcessSupport
{
    public const string ProcessName = "ApplicationImportExecutionProcess";

    /// <summary>Creates (if absent) the process record of a sealed plan with the canonical target list.</summary>
    public static async Task<ProcessRecord> StartAsync(IServiceProvider services, Uuid tenantId, Uuid batchId)
    {
        var reader = services.GetRequiredService<IAggregateReader>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var batch = await reader.HydrateAsync(new ApplicationImportBatch(tenantId, batchId));
        var sealedPlan = batch.Plan ?? throw new InvalidOperationException("The plan is not sealed.");
        var plan = await ApplicationImportContent.ReadAsync<ImportFrozenPlanIntent>(content, tenantId,
            sealedPlan.FrozenPlan, CancellationToken.None);
        var groups = await ApplicationImportContent.ReadSelectionAsync<ImportTargetGroupIntent>(content, tenantId,
            plan.TargetGroups, CancellationToken.None);
        var source = new ApplicationImportSource(tenantId, plan.SourceKey, plan.SourceNamespace).Stream;
        return await services.GetRequiredService<IProcessRecordStore>().CreateIfAbsentAsync(ProcessRecord.Start(
            ProcessKey.ForRoot(ProcessName, sealedPlan.Operation.RootOperationId,
                NativeFactReference.Of(batch.Stream, sealedPlan)), NativeFactReference.Of(batch.Stream, sealedPlan),
            sealedPlan.Operation.Episode, sealedPlan.FrozenPlan,
            [$"{source.Area}/{source.Resource}", .. groups.Select(group => $"applications/{group.ApplicationId}")],
            DateTimeOffset.UtcNow));
    }

    /// <summary>Starts (if absent) and drives the process in a fresh scope, as a worker would.</summary>
    public static async Task<ProcessRecord> RunAsync(IServiceProvider provider, IServiceProvider scopeServices,
        Uuid tenantId, Uuid batchId)
    {
        var started = await StartAsync(scopeServices, tenantId, batchId);
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProcessDriver>().RunAsync(started.Key, "test-worker",
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
    }
}

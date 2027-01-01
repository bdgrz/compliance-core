using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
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
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportProjectionTests
{
    const string Directory = "ApplicationDirectoryV2";
    const string Imports = "ApplicationImportDirectoryV1";

    [Fact]
    public async Task ShouldProjectWholeBatchOnlyGivenCommittedInitialObservations()
    {
        // Arrange: the groups are applied (provisional) but the batch has not committed.
        await using var host = new ApplicationImportHost();
        var a = Uuid.CreateVersion4();
        var b = Uuid.CreateVersion4();
        var batch = await host.StageBatchAsync();
        await host.SealPlanAsync(batch.Id, [ApplicationImportHost.Create(a, "record-a", "Alpha", "Alpha purpose"),
            ApplicationImportHost.Create(b, "record-b", "Beta", "Beta purpose")]);
        var record = await host.StartProcessAsync(batch.Id);
        foreach (var (stage, receiver, target) in new[]
                 {
                     ("claim", nameof(ClaimApplicationImportSource), record.Targets[0]),
                     ("reserve", nameof(ReserveApplicationImportTarget), record.Targets[1]),
                     ("reserve", nameof(ReserveApplicationImportTarget), record.Targets[2]),
                     ("apply", nameof(ApplyApplicationImportEffect), record.Targets[1]),
                     ("apply", nameof(ApplyApplicationImportEffect), record.Targets[2]),
                 })
            Assert.True((await host.SendAsync((await host.StepAsync(record, stage, receiver, target))!)).IsSuccess);
        await host.CatchUpAsync(Directory);
        var reader = host.Services.GetRequiredService<IApplicationDirectoryReader>();

        // Act
        var beforeA = await reader.GetAsync(host.TenantId, a, TestContext.Current.CancellationToken);
        var beforeB = await reader.GetAsync(host.TenantId, b, TestContext.Current.CancellationToken);
        var run = await host.RunProcessAsync(batch.Id);
        await host.CatchUpAsync(Directory);
        var viewA = await reader.GetAsync(host.TenantId, a, TestContext.Current.CancellationToken);
        var viewB = await reader.GetAsync(host.TenantId, b, TestContext.Current.CancellationToken);
        var history = await reader.ListRevisionsAsync(host.TenantId, a, 10, null, TestContext.Current.CancellationToken);

        // Assert: nothing is visible before the commit; afterwards every target is, at its candidate revision.
        Assert.Null(beforeA);
        Assert.Null(beforeB);
        Assert.Equal(ProcessState.Completed, run.State);
        Assert.Equal(1, viewA!.Revision);
        Assert.Equal("Alpha", viewA.Name);
        Assert.Equal("Alpha purpose", viewA.Purpose);
        Assert.Equal("import", viewA.SourceKind);
        Assert.Equal("record-a", viewA.SourceIdentifier);
        Assert.Equal(host.ActorMemberId, viewA.LastChangedByMemberId);
        Assert.Equal("Beta", viewB!.Name);
        Assert.Single(history!.Items);
    }

    [Fact]
    public async Task ShouldProjectRetirementOnlyAfterCommitGivenCompleteCurrentImpact()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var target = await host.SeedApplicationAsync(2);
        var batch = await host.StageBatchAsync("declared_complete");
        await host.SealPlanAsync(batch.Id, [host.Retire(batch.Id, target, "record-b", 2)]);
        await host.CatchUpAsync(Directory);
        var reader = host.Services.GetRequiredService<IApplicationDirectoryReader>();
        var before = await reader.GetAsync(host.TenantId, target, TestContext.Current.CancellationToken);

        // Act
        Assert.Equal(ProcessState.Completed, (await host.RunProcessAsync(batch.Id)).State);
        await host.CatchUpAsync(Directory);
        var after = await reader.GetAsync(host.TenantId, target, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("active", before!.Lifecycle);
        Assert.Equal("retired", after!.Lifecycle);
        Assert.Equal(3, after.Revision);
        Assert.Equal("Omitted by the complete source", after.Retirement!.Reason);
    }

    [Fact]
    public async Task ShouldProjectLifecycleStatesInOrderGivenBatchFacts()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var batch = await host.StageBatchAsync();
        var rowId = (await host.RowsAsync(batch)).Single().RowId;
        var directory = host.Services.GetRequiredService<IApplicationImportDirectoryReader>();
        var states = new List<string>();
        async Task Observe()
        {
            await host.CatchUpAsync(Imports);
            var view = await directory.GetAsync(host.TenantId, batch.Id);
            states.Add($"{view!.State}:{view.Revision}:{view.PendingCount}:{view.AppliedCount}");
        }

        // Act
        await Observe();
        Assert.True((await host.CorrelateAsync(batch.Id, rowId, 1, "create_new")).IsSuccess);
        await Observe();
        Assert.True((await host.AcceptAsync(batch.Id, 2)).IsSuccess);
        await Observe();
        await host.RunProcessAsync(batch.Id);
        await Observe();

        // Assert: staged, correlated, sealed (pending), then execution authorization and publication.
        Assert.Equal(["preview_ready:1:0:0", "preview_ready:2:0:0", "accepting:3:1:0", "committed:5:0:1"], states);
    }

    [Fact]
    public async Task ShouldProjectCancellationInTwoStepsGivenAcceptedThenCompleted()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var batch = await host.StageBatchAsync();
        var directory = host.Services.GetRequiredService<IApplicationImportDirectoryReader>();

        // Act
        Assert.True((await host.CancelAsync(batch.Id, 1)).IsSuccess);
        await host.CatchUpAsync(Imports);
        var canceling = await directory.GetAsync(host.TenantId, batch.Id, TestContext.Current.CancellationToken);
        await host.ReactCancellationAsync(batch.Id);
        await host.CatchUpAsync(Imports);
        var canceled = await directory.GetAsync(host.TenantId, batch.Id, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(("canceling", 2L), (canceling!.State, canceling.Revision));
        Assert.Equal(("canceled", 3L), (canceled!.State, canceled.Revision));
        Assert.Equal(0, canceled.PendingCount);
    }
}

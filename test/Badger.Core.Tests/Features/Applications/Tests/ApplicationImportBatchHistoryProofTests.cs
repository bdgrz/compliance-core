using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.History;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportBatchHistoryProofTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRejectIntermediateSubstitutionGivenSameFinalBatchVersionAndHead(bool metadataOnly)
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var batch = await host.StageBatchAsync();
        var row = Assert.Single(await host.RowsAsync(batch));
        Assert.True((await host.CorrelateAsync(batch.Id, row.RowId, 1, "create_new")).IsSuccess);
        Assert.True((await host.CorrelateAsync(batch.Id, row.RowId, 2, "create_new")).IsSuccess);
        var owner = await host.BatchAsync(batch.Id);
        var facts = new List<DomainEvent>();
        await foreach (var record in host.Events.ReadAsync(owner.Stream, 0))
            facts.Add(record.Event);
        var original = Assert.IsType<ApplicationImportRowCorrelated>(facts[1]);
        var changed = original with { Reason = metadataOnly ? original.Reason : "A different coherent earlier justification." };
        changed.AttachMetadata(metadataOnly ? original.Metadata with { EventId = Uuid.CreateVersion4() } : original.Metadata);
        facts[1] = changed;

        // Act
        var error = await Record.ExceptionAsync(async () => _ = await ApplicationImportBatchHistory.ReadAsync(
            new Records(owner.Stream, facts.ToArray()), owner, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(error);
        Assert.Equal(3, owner.Revision);
    }

    [Fact]
    public async Task ShouldKeepCompleteExternalChoicesGivenManyDistinctRowsWithoutRetainingThemInAuthority()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var input = Enumerable.Range(1, 24).Select(index => new ApplicationImportInputRow($"record-{index}",
            $"Application {index}", "The observed purpose.", null)).ToArray();
        var batch = await host.StageBatchAsync(rows: input);
        var rows = await host.RowsAsync(batch);
        for (var index = 0; index < rows.Count; index++)
            Assert.True((await host.CorrelateAsync(batch.Id, rows[index].RowId, index + 1, "create_new")).IsSuccess);
        var owner = await host.BatchAsync(batch.Id);

        // Act
        var history = await host.BatchHistoryAsync(owner);
        var retained = typeof(ApplicationImportBatch).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is ICollection { Count: > 1 }).ToArray();
        var verified = await ApplicationImportBatchRows.ReadAsync(host.Content, owner, history, CancellationToken.None);

        // Assert
        Assert.Empty(retained);
        Assert.Equal(24, history.Correlations.Count);
        Assert.Equal(24, verified.Count);
        Assert.All(rows, row => Assert.Equal(row.SourceRecordId, history.GetCorrelation(row.RowId)!.SourceRecordId));
        Assert.Null(owner.GetCorrelation(rows[0].RowId));
        Assert.Equal(25, owner.Revision);
    }

    [Fact]
    public async Task ShouldPreserveCapturedOlderBatchCutGivenLegitimateLaterCorrection()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var batch = await host.StageBatchAsync();
        var row = Assert.Single(await host.RowsAsync(batch));
        Assert.True((await host.CorrelateAsync(batch.Id, row.RowId, 1, "create_new")).IsSuccess);
        var captured = await host.BatchAsync(batch.Id);
        Assert.True((await host.CorrelateAsync(batch.Id, row.RowId, 2, "create_new")).IsSuccess);

        // Act
        var prior = await host.BatchHistoryAsync(captured);
        var current = await host.BatchHistoryAsync(await host.BatchAsync(batch.Id));

        // Assert
        Assert.Equal(2, prior.Facts.Count);
        Assert.Equal(2, prior.GetCorrelation(row.RowId)!.Revision);
        Assert.Equal(3, current.Facts.Count);
        Assert.Equal(3, current.GetCorrelation(row.RowId)!.Revision);
        Assert.True(prior.Matches(captured));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldFreezeOriginalDeclaredUnitEnvelopeGivenCommittedOrCanceledTerminalFact(bool cancel)
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var batch = await host.StageBatchAsync();
        var row = Assert.Single(await host.RowsAsync(batch));
        Assert.True((await host.CorrelateAsync(batch.Id, row.RowId, 1, "create_new")).IsSuccess);
        Assert.True((await host.AcceptAsync(batch.Id, 2)).IsSuccess);
        if (cancel)
        {
            Assert.True((await host.CancelAsync(batch.Id, 3)).IsSuccess);
            await host.ReactCancellationAsync(batch.Id);
        }
        else
            await host.RunProcessAsync(batch.Id);
        var saved = await host.BatchAsync(batch.Id);
        var terminalResult = cancel ? saved.Canceled!.OperationResult : saved.Committed!.OperationResult;

        // Act
        var result = await ApplicationImportContent.ReadAsync<MutationResultContent>(host.Content, host.TenantId,
            terminalResult!, CancellationToken.None);
        var body = Assert.IsType<StandardResponseBody>(result.Value);
        var original = await ApplicationImportContent.ReadAsync<UnitResult>(host.Content, host.TenantId,
            body.Content, CancellationToken.None);

        // Assert
        Assert.NotNull(terminalResult);
        Assert.Equal(UnitResult.Schema, result.Schema);
        Assert.Equal(new UnitResult(), original);
        Assert.Equal(5, saved.Revision);
    }

    sealed class Records(EventStreamAddress stream, DomainEvent[] facts) : IDomainEventReader
    {
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress address, ulong fromOffset,
            CancellationToken ct = default) => Enumerate(address, fromOffset, ct);
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            CancellationToken ct = default) => Enumerate(stream, 0, ct);
        async IAsyncEnumerable<DomainEventRecord> Enumerate(EventStreamAddress address, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            if (address != stream)
                yield break;
            for (var index = fromOffset; index < (ulong)facts.Length; index++)
            {
                ct.ThrowIfCancellationRequested();
                yield return new DomainEventRecord(stream, facts[index], index, EventCursor.Start);
            }
        }
    }
}

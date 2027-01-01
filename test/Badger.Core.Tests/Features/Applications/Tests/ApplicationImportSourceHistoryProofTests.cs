using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.History;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Reactors;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportSourceHistoryProofTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRejectUnselectedIntermediateSubstitutionGivenActualHydratedSourceCut(bool metadataOnly)
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        for (var index = 0; index < 3; index++)
            await FenceAsync(host, "prefix", index);
        var owner = await host.SourceAsync("prefix");
        var facts = new List<DomainEvent>();
        await foreach (var record in host.Events.ReadAsync(owner.Stream, 0))
            facts.Add(record.Event);
        var original = Assert.IsType<ApplicationImportSourceSettled>(facts[1]);
        var changed = original with
        {
            Intent = metadataOnly ? original.Intent : original.Intent with { ContentId = Uuid.CreateVersion4() },
        };
        changed.AttachMetadata(metadataOnly ? original.Metadata with { EventId = Uuid.CreateVersion4() } : original.Metadata);
        facts[1] = changed;

        // Act
        var error = await Record.ExceptionAsync(async () => _ = await ApplicationImportSourceHistory.ReadAsync(
            new Records(owner.Stream, facts.ToArray()), owner, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(error);
        Assert.Equal(3, owner.Revision);
        Assert.Null(owner.ActiveBatchId);
    }

    [Fact]
    public async Task ShouldKeepSelectedEarlierFenceGivenLaterFencedBatchAndActiveOtherHolder()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var first = await FenceAsync(host, "selected", 1);
        var second = await FenceAsync(host, "selected", 2);
        var held = await host.StageBatchAsync(key: "selected");
        await host.SealPlanAsync(held.Id, [ApplicationImportHost.Create(Uuid.CreateVersion4(), "held")]);
        var process = await host.StartProcessAsync(held.Id);
        var claim = await host.SendAsync((await host.StepAsync(process, "claim", nameof(ClaimApplicationImportSource), process.Targets[0]))!);
        Assert.True(claim.IsSuccess, claim.Error?.Message);

        // Act
        var source = await host.SourceAsync("selected", selectedBatchId: first);
        var history = await host.SourceHistoryAsync(source);

        // Assert
        Assert.True(source.Find(first)!.IsFence);
        Assert.Null(source.Find(second));
        Assert.True(source.Find(held.Id)!.IsActive);
        Assert.Equal(held.Id, source.ActiveBatchId);
        Assert.True(history.Find(second)!.IsFence);
        Assert.Empty(history.Published);
        Assert.Equal(3, source.Revision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldClassifyExactPublicationBytesGivenMissingOrCorruptRows(bool missing)
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var batch = await host.StageBatchAsync(key: "published");
        var row = Assert.Single(await host.RowsAsync(batch));
        Assert.True((await host.CorrelateAsync(batch.Id, row.RowId, 1, "create_new")).IsSuccess);
        Assert.True((await host.AcceptAsync(batch.Id, 2)).IsSuccess);
        await host.RunProcessAsync(batch.Id);
        var store = new FailedRows(host.Content, missing);

        // Act
        var read = await ApplicationImportSourceView.LoadAsync(host.Reader, store, host.Events, host.TenantId,
            "published", "applications", ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.False(read.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, read.Error!.Kind);
        Assert.Equal(missing, read.Error.IsTransient);
        Assert.Equal(2, (await host.SourceAsync("published")).Revision);
    }

    [Fact]
    public async Task ShouldRefuseForgedPlanTriggerGivenSameNativeIdentityAndCommittedDifferentPayload()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var batch = await host.StageBatchAsync();
        await host.SealPlanAsync(batch.Id, [ApplicationImportHost.Create(Uuid.CreateVersion4(), "one")]);
        DomainEventRecord? stored = null;
        await foreach (var record in host.Events.ReadAsync(batch.Stream, 0))
            if (record.Event is ApplicationImportPlanSealed)
                stored = record;
        var committed = stored ?? throw new InvalidOperationException("The committed plan was not found.");
        var original = Assert.IsType<ApplicationImportPlanSealed>(committed.Event);
        var forged = original with { TargetGroupCount = original.TargetGroupCount + 1 };
        forged.AttachMetadata(original.Metadata);
        var reactor = host.Services.GetRequiredService<ImportSourceAdmissionReactor>();
        var source = new DomainEventRecord(committed.Stream, forged, committed.ResourceOffset, committed.NextCursor);

        // Act
        var error = await Record.ExceptionAsync(async () => await reactor.HandleAsync(
            AdministratorTransitionHost.ReactionOf<ApplicationImportPlanSealed>(source), CancellationToken.None));

        // Assert
        var refused = Assert.IsType<ReactionCommandFailedException>(error);
        Assert.False(refused.Error.IsTransient);
        Assert.Equal(0, (await host.SourceAsync()).Revision);
        Assert.Null((await host.BatchAsync(batch.Id)).Committed);
    }

    static async Task<Uuid> FenceAsync(ApplicationImportHost host, string key, int index)
    {
        var batch = await host.StageBatchAsync(key: key);
        await host.SealPlanAsync(batch.Id, [ApplicationImportHost.Create(Uuid.CreateVersion4(), $"record-{index}")]);
        Assert.True((await host.CancelAsync(batch.Id, 2)).IsSuccess);
        await host.ReactCancellationAsync(batch.Id);
        return batch.Id;
    }

    sealed class FailedRows(IImmutableContentStore inner, bool missing) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => reference.Schema == "import-planned-row.v1"
            ? throw (missing ? new ImmutableContentUnavailableException("The exact published rows are temporarily absent.")
                : new ImmutableContentIntegrityException("The exact published rows failed verification."))
            : inner.ReadVerifiedAsync(realm, reference, ct);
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

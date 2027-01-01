using Badger.Tests.Hosting.Persistence;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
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
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.Applications.Tests;

/// <summary>
///     Design trace LOCK-10 for declared applications: one response reads every application at one global frontier,
///     so a batch publication that lands after the cut is invisible to every later page of the same logical read.
/// </summary>
public sealed class ApplicationPublicationCutTests
{
    [Fact]
    public async Task ShouldKeepPublicationCutGivenLaterCommitBetweenListPages()
    {
        // Arrange: two create targets are held and applied, the batch is not committed yet.
        await using var host = new ApplicationImportHost();
        var (streams, serializer) = Scripted();
        var a = Uuid.CreateVersion4();
        var b = Uuid.CreateVersion4();
        var batch = await host.StageBatchAsync();
        await host.SealPlanAsync(batch.Id, [ApplicationImportHost.Create(a, "record-a"),
            ApplicationImportHost.Create(b, "record-b")]);
        var record = await host.StartProcessAsync(batch.Id);
        await StepAsync(host, record, "claim", nameof(ClaimApplicationImportSource), record.Targets[0]);
        foreach (var target in new[] { a, b }.OrderBy(id => ApplicationImportEffects.TargetKey(id),
                     StreamKeyOrder.Instance).Select(ApplicationImportEffects.TargetKey))
        {
            await StepAsync(host, record, "reserve", nameof(ReserveApplicationImportTarget), target);
            await StepAsync(host, record, "apply", nameof(ApplyApplicationImportEffect), target);
        }

        var batchStream = host.NewBatch(batch.Id).Stream;
        await CopyAsync(host, streams, serializer, host.NewApplication(a).Stream);
        await CopyAsync(host, streams, serializer, host.NewApplication(b).Stream);
        var copied = await CopyAsync(host, streams, serializer, batchStream);
        var publication = new ApplicationPublicationReader(new FitzAuthoritativeSnapshotReader(streams, serializer));
        var first = await publication.BeginAsync(TestContext.Current.CancellationToken);

        // Act: the batch publishes after the cut, between two pages of one logical read.
        var commit = await host.SendAsync((await host.StepAsync(record, "publish",
            nameof(CommitApplicationImportBatch)))!);
        await CopyAsync(host, streams, serializer, batchStream, skip: copied);
        var pageOne = await first.ReadAsync(host.TenantId, a, TestContext.Current.CancellationToken);
        var resumed = await publication.ResumeAsync(first.Cut.GlobalWatermarkExclusive, TestContext.Current.CancellationToken);
        var pageTwo = await resumed.ReadAsync(host.TenantId, b, TestContext.Current.CancellationToken);
        var next = await publication.BeginAsync(TestContext.Current.CancellationToken);
        var freshA = await next.ReadAsync(host.TenantId, a, TestContext.Current.CancellationToken);
        var freshB = await next.ReadAsync(host.TenantId, b, TestContext.Current.CancellationToken);

        // Assert: neither page sees the later publication; the next logical read sees it for every target.
        Assert.True(commit.IsSuccess, commit.Error?.Message);
        Assert.False(pageOne.IsCreated);
        Assert.False(pageTwo.IsCreated);
        Assert.Equal(first.Cut.GlobalWatermarkExclusive, resumed.Cut.GlobalWatermarkExclusive);
        Assert.True(next.Cut.GlobalWatermarkExclusive > first.Cut.GlobalWatermarkExclusive);
        Assert.True(freshA.IsCreated);
        Assert.True(freshB.IsCreated);
        Assert.Equal(1, freshA.Revision);
        Assert.Equal(1, freshB.Revision);
    }

    [Fact]
    public async Task ShouldExcludeFirstAppendGivenEmptyCutThenNextCutIncludesIt()
    {
        // Arrange: nothing exists yet, so the captured frontier is zero.
        var (streams, serializer) = Scripted();
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var publication = new ApplicationPublicationReader(new FitzAuthoritativeSnapshotReader(streams, serializer));
        var empty = await publication.BeginAsync(TestContext.Current.CancellationToken);
        var declared = new DeclaredApplication(tenantId, applicationId);
        Assert.True(declared.Declare("Payroll", "Run payroll", null, Uuid.CreateVersion4(), "Manager",
            DateTimeOffset.UtcNow).IsSuccess);
        streams.Append(declared.Stream, serializer.Serialize(
            new AggregateScenario<DeclaredApplication>(declared).PendingEvents.Single()).ToArray());

        // Act
        var original = await empty.ReadAsync(tenantId, applicationId, TestContext.Current.CancellationToken);
        var later = await (await publication.BeginAsync(TestContext.Current.CancellationToken)).ReadAsync(tenantId,
            applicationId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(0UL, empty.Cut.GlobalWatermarkExclusive);
        Assert.False(original.IsCreated);
        Assert.True(later.IsCreated);
    }

    [Fact]
    public async Task ShouldFailClosedGivenWithheldApplicationRecord()
    {
        // Arrange
        var (streams, serializer) = Scripted();
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        streams.Append(new EventStreamAddress(tenantId.ToString(), DeclaredApplication.Area, applicationId.ToString()),
            Array.Empty<byte>(), filtered: true);
        var cut = await new ApplicationPublicationReader(new FitzAuthoritativeSnapshotReader(streams, serializer))
            .BeginAsync(TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            await cut.ReadAsync(tenantId, applicationId, TestContext.Current.CancellationToken));

        // Assert: a withheld page is a failed read, never an absent application.
        Assert.IsType<SourceFactVerificationException>(failure);
    }

    [Fact]
    public void ShouldCarryTheCutWatermarkGivenListCursor()
    {
        // Arrange
        var wrapped = ApplicationPublicationCursor.Wrap(42, "application_import_missing_v1:a:b:1:2:3");

        // Act
        var unwrapped = ApplicationPublicationCursor.Unwrap(wrapped);
        var first = ApplicationPublicationCursor.Unwrap(null);
        var invalid = ApplicationPublicationCursor.Unwrap("publication_cut_v1:x:inner");

        // Assert
        Assert.Equal(42UL, unwrapped.Value.Watermark);
        Assert.Equal("application_import_missing_v1:a:b:1:2:3", unwrapped.Value.Inner);
        Assert.Null(first.Value.Watermark);
        Assert.Null(first.Value.Inner);
        Assert.Equal(RequestErrorKind.Validation, invalid.Error?.Kind);
        Assert.Null(ApplicationPublicationCursor.Wrap(42, null));
    }

    static (ScriptedStreamClient Streams, IDomainEventSerializer Serializer) Scripted()
    {
        var provider = EventPersistenceFrameTests.Compose();
        return (new ScriptedStreamClient(), provider.GetRequiredService<IDomainEventSerializer>());
    }

    static async Task<int> CopyAsync(ApplicationImportHost host, ScriptedStreamClient streams,
        IDomainEventSerializer serializer, EventStreamAddress stream, int skip = 0)
    {
        var index = 0;
        await foreach (var record in host.Events.ReadAsync(stream, 0))
        {
            if (index++ < skip)
                continue;
            streams.Append(stream, serializer.Serialize(record.Event).ToArray());
        }

        return index;
    }

    static async Task StepAsync(ApplicationImportHost host, ProcessRecord record, string stage, string receiver,
        string target)
    {
        var result = await host.SendAsync((await host.StepAsync(record, stage, receiver, target))!);
        Assert.True(result.IsSuccess, result.Error?.Message);
    }
}

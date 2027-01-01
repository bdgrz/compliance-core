using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.History;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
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
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.Independence.Tests;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
using Badger.Features.Work.Handlers;
using Badger.Features.Work.Readers;
namespace Badger.Tests.Features.Work.Tests;

public sealed class WeeklyWorkDigestReceiverRecoveryTests
{
    [Fact]
    public async Task ShouldRecoverOneAdmissionGivenDeliveryAppendCommittedBeforeUnknownResponse()
    {
        // Arrange
        await using var fixture = new WeeklyWorkDigestCommandHandlerTests.Fixture();
        var user = Uuid.CreateVersion4();
        var member = RbacIds.Member(fixture.TenantId, user);
        var digest = await fixture.ScheduleOneAsync(user);
        var source = await fixture.FindEventIdAsync<WeeklyWorkDigestScheduled>(digest);
        var request = new DeliverWeeklyWorkDigest(Uuid.CreateVersion4(), fixture.TenantId, member, digest, source,
            1, 1, WeeklyWorkDigest.DeliveryKeyFor(digest, 1));
        var lost = new CommitThenFailOnceExecutor(fixture.Executor);
        var operations = new WeeklyDigestOperations(new NativeOperationExecutor(fixture.Reader, lost, fixture.Content),
            fixture.Events, fixture.Sources, fixture.Content, new WeeklyWorkDigestRecipientResolver(fixture.Reader, new UnusedAddresses()), fixture.Clock);
        // A recipient resolver with no addresses would suppress a fresh request; use a current eligible recipient via normal handler first.
        // The injected lost response applies to an exact new NoChange receipt, whose existing attempt skips fresh recipients.
        Assert.True((await fixture.DeliveryHandler().HandleAsync(WeeklyWorkDigestCommandHandlerTests.Fixture.DeliveryContext(request, source), CancellationToken.None)).IsSuccess);
        var noChange = request with { CommandId = Uuid.CreateVersion4(), ExpectedRevision = 2 };

        // Act
        var recovered = await new DeliverWeeklyWorkDigestHandler(operations).HandleAsync(
            WeeklyWorkDigestCommandHandlerTests.Fixture.DeliveryContext(noChange, source), CancellationToken.None);
        var replay = await fixture.DeliveryHandler().HandleAsync(
            WeeklyWorkDigestCommandHandlerTests.Fixture.DeliveryContext(noChange, source), CancellationToken.None);
        var history = await new WorkDigestHistoryReader(fixture.Reader, fixture.Events, fixture.Sources).ReadWeeklyAsync(fixture.TenantId, digest, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(recovered.IsSuccess, recovered.Error?.Message);
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(3, history.View.Revision);
        Assert.Single(history.View.DeliveryAttempts);
        Assert.Single(history.Facts.OfType<WeeklyWorkDigestDeliveryRequested>(), fact => fact.NoChange && fact.Operation.LogicalId == noChange.CommandId);
    }

    [Theory]
    [InlineData("physical")]
    [InlineData("realm")]
    [InlineData("global")]
    [InlineData("source")]
    [InlineData("actor")]
    [InlineData("intent")]
    [InlineData("no_change")]
    [InlineData("result")]
    public async Task ShouldRefuseContradictoryNativeReceiverGivenExactHydratedHistory(string fault)
    {
        // Arrange
        await using var fixture = new WeeklyWorkDigestCommandHandlerTests.Fixture();
        var user = Uuid.CreateVersion4();
        var digest = await fixture.ScheduleOneAsync(user);
        var source = await fixture.FindEventIdAsync<WeeklyWorkDigestScheduled>(digest);
        var request = new DeliverWeeklyWorkDigest(Uuid.CreateVersion4(), fixture.TenantId,
            RbacIds.Member(fixture.TenantId, user), digest, source, 1, 1, WeeklyWorkDigest.DeliveryKeyFor(digest, 1));
        Assert.True((await fixture.DeliveryHandler().HandleAsync(WeeklyWorkDigestCommandHandlerTests.Fixture.DeliveryContext(request, source), CancellationToken.None)).IsSuccess);
        var before = await new WorkDigestHistoryReader(fixture.Reader, fixture.Events, fixture.Sources).ReadWeeklyAsync(fixture.TenantId, digest, TestContext.Current.CancellationToken);
        var fact = Assert.Single(before.Facts.OfType<WeeklyWorkDigestDeliveryRequested>());
        var changed = fault switch
        {
            "physical" => fact with { SourceProof = fact.SourceProof with { PhysicalPosition = fact.SourceProof.PhysicalPosition + 1 } },
            "realm" => fact with { SourceProof = fact.SourceProof with { RealmPosition = fact.SourceProof.RealmPosition + 1 } },
            "global" => fact with { SourceProof = fact.SourceProof with { GlobalPosition = fact.SourceProof.GlobalPosition + 1 } },
            "source" => fact with { SourceProof = fact.SourceProof with { Source = new EventStreamAddress(fixture.TenantId.ToString(), WeeklyWorkDigest.Area, Uuid.CreateVersion4().ToString()) } },
            "actor" => fact with { OriginalActor = fact.OriginalActor with { Subject = "another-process" } },
            "intent" => fact with { Authored = fact.Authored with { ExpectedRevision = 999 } },
            "no_change" => fact with { NoChange = true },
            "result" => fact with { OperationResult = fact.ResponseContent },
            _ => throw new InvalidOperationException()
        };
        changed.AttachMetadata(fact.Metadata);
        var raw = new AlteredEvents(fixture.Events, record => record.Event.Metadata.EventId == fact.Metadata.EventId ? record with { Event = changed } : record);
        var owner = await fixture.Reader.HydrateAsync(new WeeklyWorkDigest(fixture.TenantId, digest), TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(async () => await WeeklyWorkDigestHistory.ReadAsync(raw, fixture.Sources, owner, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsAssignableFrom<ImmutableContentIntegrityException>(failure);
        Assert.IsNotType<ImmutableContentUnavailableException>(failure);
    }

    sealed class UnusedAddresses : IEmailAddressDirectoryReader
    {
        public ValueTask<EmailAddressView?> GetAsync(string emailAddress, CancellationToken ct = default) => ValueTask.FromResult<EmailAddressView?>(null);
        public ValueTask<Page<EmailAddressView>> ListAsync(Uuid userId, int? limit, string? cursor, CancellationToken ct = default) => ValueTask.FromResult(new Page<EmailAddressView>([], null));
    }
    sealed class AlteredEvents(IDomainEventReader inner, Func<DomainEventRecord, DomainEventRecord> alter) : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(stream, fromOffset, ct))
                yield return alter(record);
        }
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(pattern, cursor, ct))
                yield return alter(record);
        }
    }
}

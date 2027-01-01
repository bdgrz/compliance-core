using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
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
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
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
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class PracticeCommitmentNativeHistoryTests
{
    [Theory]
    [InlineData("valid")]
    [InlineData("commit_actor")]
    [InlineData("settlement_revision")]
    public async Task ShouldVerifyPracticeHistoryBeforeReturningHydratedOwnerGivenPersistedFacts(string fault)
    {
        // Arrange
        await using var host = new IndependenceHost();
        var subject = Uuid.CreateVersion4();
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.Staff,
            subject, "attest", Uuid.CreateVersion4(), Uuid.CreateVersion4(), host.MemberReference, IndependenceHost.At);
        var original = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff, subject));
        var facts = await FactsAsync(host, original);
        if (fault == "commit_actor")
        {
            var committed = Assert.IsType<PracticeIndependenceCommitted>(facts[1]);
            var changed = committed with
            {
                Operation = committed.Operation with { Actor = ActorReference.ForFirmStaff(Uuid.CreateVersion4(), "Other") },
            };
            changed.AttachMetadata(committed.Metadata);
            facts[1] = changed;
        }
        else if (fault == "settlement_revision")
        {
            var settled = Assert.IsType<PracticeIndependenceReservationSettled>(facts[2]);
            var changed = settled with { Revision = settled.Revision + 1 };
            changed.AttachMetadata(settled.Metadata);
            facts[2] = changed;
        }
        var events = new InMemoryEventStore();
        await events.AppendAsync(original.Stream, 0, facts, TestContext.Current.CancellationToken);
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(events);
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = new PracticeCommitmentAggregateReader(
            scope.ServiceProvider.GetRequiredService<IAggregateReader>(), events);
        PracticeIndependenceCommitment? hydrated = null;

        // Act
        var failure = await Record.ExceptionAsync(async () => hydrated = await reader.HydrateAsync(
            new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff, subject), TestContext.Current.CancellationToken));

        // Assert
        if (fault == "valid")
        {
            Assert.Null(failure);
            Assert.Equal(1UL, hydrated!.Revision);
            Assert.Equal("attest", hydrated.Practice);
            Assert.False(hydrated.Uses.HasActiveUse);
        }
        else
        {
            Assert.IsType<ImmutableContentIntegrityException>(failure);
            Assert.Null(hydrated);
        }
    }

    [Theory]
    [InlineData("payload")]
    [InlineData("event_id")]
    [InlineData("truncate")]
    public async Task ShouldRejectAlternateHistoricalPrefixGivenCapturedPracticeAuthority(string fault)
    {
        // Arrange
        await using var host = new IndependenceHost();
        var subject = Uuid.CreateVersion4();
        for (var index = 0; index < 3; index++)
            await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.Staff,
                subject, "attest", Uuid.CreateVersion4(), Uuid.CreateVersion4(), host.MemberReference, IndependenceHost.At);
        var owner = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff, subject));
        var facts = await FactsAsync(host, owner);
        if (fault == "truncate")
            facts = facts[..^1];
        else
        {
            var original = (PracticeIndependenceCommitted)facts[4];
            var changed = original with { };
            if (fault == "event_id")
                changed.AttachMetadata(original.Metadata with { EventId = Uuid.CreateVersion4() });
            else
            {
                var first = (PracticeIndependenceReserved)facts[3];
                var different = Uuid.CreateVersion4();
                var reserved = first with { EngagementId = different };
                reserved.AttachMetadata(first.Metadata);
                facts[3] = reserved;
                changed = original with { EngagementId = different };
                changed.AttachMetadata(original.Metadata);
            }
            facts[4] = changed;
        }

        // Act
        var failure = await Record.ExceptionAsync(async () => _ = await PracticeCommitmentHistory.ReadAsync(new Records(owner.Stream, facts), owner, TestContext.Current.CancellationToken));

        // Assert
        if (fault == "truncate")
            Assert.IsType<ImmutableContentUnavailableException>(failure);
        else
            Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.Equal(3UL, owner.Revision);
        Assert.Equal("attest", owner.Practice);
    }

    [Fact]
    public async Task ShouldReadOriginalSelectedCommitmentGivenLaterSettledCommitments()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var subject = Uuid.CreateVersion4();
        var firstRoot = Uuid.CreateVersion4();
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.Staff,
            subject, "attest", Uuid.CreateVersion4(), firstRoot, host.MemberReference, IndependenceHost.At);
        var stream = PracticeSubjects.Stream(host.Tenant, PracticeSubjectKind.Staff, subject);
        var key = new ReservationKey(firstRoot, stream, 1, stream, "actual_staff_assignment");
        var captured = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant,
            PracticeSubjectKind.Staff, subject, selectedReservation: key));
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.Staff,
            subject, "attest", Uuid.CreateVersion4(), Uuid.CreateVersion4(), host.MemberReference, IndependenceHost.At);

        // Act
        var original = await PracticeCommitmentHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), captured, TestContext.Current.CancellationToken);
        var current = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant,
            PracticeSubjectKind.Staff, subject, selectedReservation: key));
        var history = await PracticeCommitmentHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), current, TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(original.Commitments);
        Assert.Equal(2, history.Commitments.Count);
        Assert.Equal(original.CommitmentOf(key), current.CommitmentOf(key));
        Assert.Equal(firstRoot, current.CommitmentOf(key)!.Operation.RootOperationId);
        Assert.Null(history.CommitmentOf(key with { FirstOwner = new ServiceEngagementIndependence(host.Tenant, Uuid.CreateVersion4()).Stream }));
        Assert.False(current.Uses.HasActiveUse);
        Assert.Equal(2, history.Assignments().Count);
    }

    static async Task<DomainEvent[]> FactsAsync(IndependenceHost host, PracticeIndependenceCommitment owner)
    {
        var found = new List<DomainEvent>();
        await foreach (var record in host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>().ReadAsync(owner.Stream, 0))
            found.Add(record.Event);
        return found.ToArray();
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

using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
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
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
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
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class FirmStaffNativeHistoryTests
{
    [Theory]
    [InlineData("payload")]
    [InlineData("event_id")]
    [InlineData("truncate")]
    public async Task ShouldRejectAlternateRawPrefixGivenCapturedNativeStaffCut(string fault)
    {
        // Arrange
        await using var host = new IndependenceHost();
        var staff = await host.RegisterStaffAsync();
        await FirmStaffFacts.SetStatusAsync(host.Provider, staff.StaffMemberId, false, "Original intermediate status");
        await FirmStaffFacts.SetStatusAsync(host.Provider, staff.StaffMemberId, true, "Unchanged latest status");
        var owner = await host.HydrateAsync(new FirmStaffRecord(staff.StaffMemberId));
        var facts = await FactsAsync(host, owner);
        if (fault == "truncate")
            facts = facts[..^1];
        else
        {
            var original = (FirmStaffChangeRecorded)facts[^2];
            var changed = fault == "payload" ? original with { Reason = "A different intermediate status" } : original with { };
            changed.AttachMetadata(fault == "event_id" ? original.Metadata with { EventId = Uuid.CreateVersion4() } : original.Metadata);
            facts[^2] = changed;
        }

        // Act
        var error = await Record.ExceptionAsync(async () => _ = await FirmStaffHistory.ReadAsync(new Records(owner.Stream, facts), owner, TestContext.Current.CancellationToken));

        // Assert
        if (fault == "truncate")
            Assert.IsType<ImmutableContentUnavailableException>(error);
        else
            Assert.IsType<ImmutableContentIntegrityException>(error);
        Assert.Equal(3UL, owner.Revision);
        Assert.Equal(3UL, (await host.HydrateAsync(new FirmStaffRecord(staff.StaffMemberId))).Revision);
    }

    [Fact]
    public async Task ShouldRejectUnselectedDuplicateLogicalStatusGivenInstalledDefaultReader()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var staff = await host.RegisterStaffAsync();
        await FirmStaffFacts.SetStatusAsync(host.Provider, staff.StaffMemberId, false, "First status");
        var owner = await host.HydrateAsync(new FirmStaffRecord(staff.StaffMemberId));
        var original = owner.Latest!;
        var duplicate = original with
        {
            Revision = owner.Revision + 1,
            Operation = original.Operation with { OriginalExpectedRevision = owner.Revision },
        };
        duplicate.AttachMetadata(original.Metadata with
        {
            EventId = Uuid.CreateVersion4(),
            AggregateVersion = owner.Version + 1,
        });
        await host.Scope.ServiceProvider.GetRequiredService<IEventStore>().AppendAsync(owner.Stream,
            owner.CommittedStreamPosition, [duplicate], CancellationToken.None);

        // Act
        var failure = await Record.ExceptionAsync(async () => _ = await host.HydrateAsync(new FirmStaffRecord(staff.StaffMemberId)));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.Contains("repeated logical operation", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldPreserveCapturedEarlierStaffCutGivenLaterValidStatusAppend()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var staff = await host.RegisterStaffAsync();
        var captured = await host.HydrateAsync(new FirmStaffRecord(staff.StaffMemberId));
        await FirmStaffFacts.SetStatusAsync(host.Provider, staff.StaffMemberId, false);

        // Act
        var history = await FirmStaffHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), captured, TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(history.Changes);
        Assert.True(history.Matches(captured.Latest!));
        Assert.Equal(1UL, captured.Revision);
        Assert.Equal(2UL, (await host.HydrateAsync(new FirmStaffRecord(staff.StaffMemberId))).Revision);
    }

    [Fact]
    public async Task ShouldRejectForgedRegistrationCheckpointGivenActualCommittedNativeSource()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var staff = await host.RegisterStaffAsync();
        var owner = await host.HydrateAsync(new FirmStaffRecord(staff.StaffMemberId));
        var original = owner.Accepted!;
        var forged = original with { Intent = original.Intent with { Sha256 = new string('f', 64) } };
        forged.AttachMetadata(original.Metadata);
        var services = host.Scope.ServiceProvider;

        // Act
        var failure = await Record.ExceptionAsync(() => FirmStaffSource.VerifyAsync(
            services.GetRequiredService<ISourceFactResolver>(), host.Content, owner.Stream, 0, forged, CancellationToken.None));

        // Assert
        Assert.IsType<SourceFactVerificationException>(failure);
        Assert.Equal(1UL, owner.Revision);
        Assert.Equal(owner.Id, original.Metadata.AggregateId);
        Assert.NotEqual(staff.StaffMemberId, owner.Id);
    }

    static async Task<DomainEvent[]> FactsAsync(IndependenceHost host, FirmStaffRecord owner)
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

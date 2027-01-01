using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class ServiceEngagementNativeHistoryTests
{
    [Theory]
    [InlineData("payload")]
    [InlineData("event_id")]
    [InlineData("truncate")]
    public async Task ShouldRejectAlternateIntermediatePrefixGivenCapturedEngagementAuthority(string fault)
    {
        // Arrange
        await using var host = new IndependenceHost();
        var lead = await host.RegisterStaffAsync();
        var id = Uuid.CreateVersion4();
        Assert.True((await host.SendAsync(new CreateServiceEngagement(host.Tenant, id, 0, IndependenceHost.Draft(lead)))).IsSuccess);
        for (var revision = 1; revision <= 2; revision++)
            Assert.True((await host.SendAsync(new AmendServiceEngagement(Uuid.CreateVersion4(), host.Tenant, id,
                revision, IndependenceHost.Draft(lead, "Scope " + revision)))).IsSuccess);
        var owner = await host.HydrateAsync(new ServiceEngagementIndependence(host.Tenant, id));
        var facts = (await host.EventsAsync<DomainEvent>(owner.Stream)).ToArray();
        if (fault == "truncate")
            facts = facts[..^1];
        else
        {
            var original = (ServiceEngagementMutationRecorded)facts[1];
            var changed = fault == "payload" ? original with { Change = original.Change with { ContentId = Uuid.CreateVersion4() } } : original with { };
            changed.AttachMetadata(fault == "event_id" ? original.Metadata with { EventId = Uuid.CreateVersion4() } : original.Metadata);
            facts[1] = changed;
        }

        // Act
        var failure = await Record.ExceptionAsync(async () => _ = await ServiceEngagementHistory.ReadAsync(new Records(owner.Stream, facts), owner, TestContext.Current.CancellationToken));

        // Assert
        if (fault == "truncate")
            Assert.IsType<ImmutableContentUnavailableException>(failure);
        else
            Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.Equal(3UL, owner.Revision);
    }

    [Fact]
    public async Task ShouldRetainFullDecisionHistoryOutsideOwnerGivenManyMaterializedAcknowledgements()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var lead = await host.RegisterStaffAsync();
        var id = Uuid.CreateVersion4();
        Assert.True((await host.SendAsync(new CreateServiceEngagement(host.Tenant, id, 0, IndependenceHost.Draft(lead)))).IsSuccess);
        Uuid first = default;
        for (var index = 0; index < 16; index++)
        {
            var command = await PersonalDecisionFacts.AcknowledgementAsync(host, id);
            if (index == 0)
                first = command.AcknowledgementId;
            Assert.True((await host.HttpAsync(command)).IsSuccess);
            var process = await PersonalDecisionFacts.RunAsync(host.Provider, host.Tenant, id, command.AcknowledgementId);
            Assert.Equal(Badger.Features.Processes.Processes.ProcessState.Completed, process.State);
        }

        // Act
        var owner = await host.HydrateAsync(new ServiceEngagementIndependence(host.Tenant, id));
        var history = await ServiceEngagementHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), owner, TestContext.Current.CancellationToken);
        var selected = await host.HydrateAsync(new ServiceEngagementIndependence(host.Tenant, id, selectedRootId: first));

        // Assert
        Assert.Equal(16, history.Decisions.Count);
        Assert.All(history.Decisions.Values, decision => Assert.NotNull(decision.Materialized));
        Assert.NotNull(selected.DecisionOf(first)!.Materialized);
        Assert.Null(owner.DecisionOf(first));
        Assert.False(owner.HasPendingPersonalDecision);
        Assert.NotNull(owner.CurrentDecision(EngagementPersonalDecisionKind.ManagementAcknowledgement));
        Assert.Equal(1UL, owner.Revision);
    }

    sealed class Records(EventStreamAddress stream, IReadOnlyList<DomainEvent> facts) : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress source, ulong offset = 0,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            for (var index = offset; source == stream && index < (ulong)facts.Count; index++)
            {
                ct.ThrowIfCancellationRequested();
                yield return new DomainEventRecord(stream, facts[(int)index], index, EventCursor.Start);
            }
            await Task.CompletedTask;
        }
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern source, EventCursor cursor,
            CancellationToken ct = default) => throw new NotSupportedException();
    }
}

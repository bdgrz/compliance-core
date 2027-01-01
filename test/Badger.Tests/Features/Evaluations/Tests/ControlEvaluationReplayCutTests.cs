using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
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
using Badger.Features.Evaluations.History;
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
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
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
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Handlers;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Evaluations.Tests;

public sealed class ControlEvaluationReplayCutTests
{
    [Theory]
    [InlineData("payload")]
    [InlineData("event_id")]
    [InlineData("truncate")]
    public async Task ShouldRejectDifferentRawPrefixGivenActualHydratedEvaluationCut(string fault)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var state = await SeedAsync(fixture);
        var facts = Alternate(state.Facts, fault);

        // Act
        var error = await Record.ExceptionAsync(async () => _ = await ControlEvaluationHistory.ReadAsync(
            new Records(state.Owner.Stream, facts), state.Owner, TestContext.Current.CancellationToken));

        // Assert
        if (fault == "truncate")
            Assert.IsType<ImmutableContentUnavailableException>(error);
        else
            Assert.IsType<ImmutableContentIntegrityException>(error);
        Assert.Equal(3, state.Owner.Revision);
    }

    [Fact]
    public async Task ShouldRejectDifferentPreparedPrefixGivenSameVersionTailAndLatestFact()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var state = await SeedAsync(fixture);
        var store = new InMemoryEventStore();
        await store.AppendAsync(state.Owner.Stream, 0, Alternate(state.Facts, "event_id"), TestContext.Current.CancellationToken);
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(store);
        services.AddSingleton<IDomainEventReader>(store);
        services.AddPortia();
        services.AddVerifiedEvaluationReader();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var alternateReader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var alternate = await alternateReader.HydrateAsync(new ControlEvaluation(fixture.TenantId, state.Owner.Id), TestContext.Current.CancellationToken);
        await using var originalScope = fixture.Provider.CreateAsyncScope();
        var original = originalScope.ServiceProvider;
        var reader = original.GetRequiredService<IAggregateReader>();
        var native = new NativeOperationExecutor(reader, scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(),
            fixture.Content);
        var handler = new RecordControlEvaluationStepHandler(native, original.GetRequiredService<ControlEvaluationReader>(),
            fixture.Content, TimeProvider.System);
        var command = ControlEvaluationTests.Record(fixture, state.View, 0);
        var context = new InventoryRequestContext<RecordControlEvaluationStep>(command,
            ProgramManagementServices.Actor(fixture.OwnerUserId));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);
        var after = await alternateReader.HydrateAsync(new ControlEvaluation(fixture.TenantId, state.Owner.Id), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(state.Owner.Version, alternate.Version);
        Assert.Equal(state.Owner.CommittedStreamPosition, alternate.CommittedStreamPosition);
        Assert.Equal(state.Owner.Latest, alternate.Latest);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.True(result.Error!.IsTransient);
        Assert.Equal(3, after.Revision);
    }

    [Fact]
    public async Task ShouldPreserveCapturedEarlierCutGivenLegitimateLaterStepCorrection()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var state = await SeedAsync(fixture);
        await fixture.AsAsync(fixture.OwnerUserId, ControlEvaluationTests.Record(fixture, state.View, 0));

        // Act
        var history = await ControlEvaluationHistory.ReadAsync(fixture.Provider.GetRequiredService<IDomainEventReader>(),
            state.Owner, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(3, history.Count);
        Assert.Equal(3, state.Owner.Revision);
    }

    static async Task<Seed> SeedAsync(OperationsFixture fixture)
    {
        var current = await ControlEvaluationTests.StartAsync(fixture);
        current = await fixture.AsAsync(fixture.OwnerUserId, ControlEvaluationTests.Record(fixture, current, 0));
        current = await fixture.AsAsync(fixture.OwnerUserId, ControlEvaluationTests.Record(fixture, current, 1));
        var owner = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlEvaluation(fixture.TenantId, current.EvaluationId));
        var facts = new List<DomainEvent>();
        await foreach (var record in fixture.Provider.GetRequiredService<IDomainEventReader>().ReadAsync(owner.Stream, 0,
                           CancellationToken.None))
            facts.Add(record.Event);
        return new Seed(current, owner, facts.ToArray());
    }

    static DomainEvent[] Alternate(DomainEvent[] originalFacts, string fault)
    {
        if (fault == "truncate")
            return originalFacts[..^1];
        var facts = originalFacts.ToArray();
        var original = Assert.IsType<ControlEvaluationStepRecorded>(facts[1]);
        var changed = fault == "payload" ? original with { StepId = Uuid.CreateVersion4() } : original with { };
        changed.AttachMetadata(fault == "event_id"
            ? original.Metadata with { EventId = Uuid.CreateVersion4() } : original.Metadata);
        facts[1] = changed;
        return facts;
    }

    sealed record Seed(ControlEvaluationView View, ControlEvaluation Owner, DomainEvent[] Facts);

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

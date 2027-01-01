using System.Collections.Concurrent;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Incidents.Commands;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
namespace Badger.Tests.Features.Work.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class ConcurrentOccurrenceSubmissionTests
{
    [Fact]
    public async Task ShouldRetainOneAttributionAndReviewItemGivenCompetingPersonalSubmissions()
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        await source.PlanAsync(backup: new OperatingHolder("member", source.BackupMemberId));
        var occurrence = (await source.OccurrencesAsync("missed"))[0];
        Assert.Equal(0, occurrence.Revision);
        var events = source.Provider.GetRequiredService<IEventStore>();
        var target = new ControlOccurrence(source.TenantId, source.ProgramId, source.ControlId,
            occurrence.OccurrenceId);
        var before = await ProgramManagementServices.HydrateAsync(source.Provider, target);
        var barrier = new CompetingAppendStore(events, target.Stream, before.CommittedStreamPosition);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(source, barrier, database.ConnectionString);
        var owner = source.Attest(occurrence) with { Notes = "Owner submission" };
        var backup = source.Attest(occurrence) with { Notes = "Backup submission" };

        // Act
        var results = await Task.WhenAll(
            SubmitAsync(provider, source.OwnerUserId, owner),
            SubmitAsync(provider, source.BackupUserId, backup));
        var after = await ProgramManagementServices.HydrateAsync(provider,
            new ControlOccurrence(source.TenantId, source.ProgramId, source.ControlId, occurrence.OccurrenceId));
        var records = new List<DomainEventRecord>();
        await foreach (var record in events.ReadAsync(target.Stream, before.CommittedStreamPosition, CancellationToken.None))
            records.Add(record);
        await ProjectAsync(provider, source.TenantId);
        var queue = await ReviewWorkAsync(provider, source, source.ReviewerUserId);
        await using var replayDatabase = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        await using var replayProvider = Compose(source, events, replayDatabase.ConnectionString);
        await ProjectAsync(replayProvider, source.TenantId);
        await ProjectAsync(replayProvider, source.TenantId);
        var replayed = await ReviewWorkAsync(replayProvider, source, source.ReviewerUserId);
        var population = await PersonalOccurrenceProofTransportTests.HttpAsync(replayProvider, source.ReviewerUserId,
            new ListControlOccurrences(source.TenantId, source.ProgramId, source.ControlId));

        // Assert
        var winner = Assert.Single(results, result => result.Result is { IsSuccess: true }).Result!.Value;
        var loser = Assert.Single(results, result => result.Result is { IsSuccess: false }).Result!.Value;
        Assert.Equal(RequestErrorKind.Conflict, loser.Error!.Kind);
        Assert.Equal(2, barrier.Arrivals);
        Assert.All(barrier.ExpectedPositions, position => Assert.Equal(before.CommittedStreamPosition, position));
        Assert.All(barrier.BatchSizes, count => Assert.Equal(2, count));
        Assert.Equal(before.CommittedStreamPosition + 2, after.CommittedStreamPosition);
        Assert.Equal(2, records.Count);
        var opened = Assert.IsType<ControlOccurrenceOpened>(records[0].Event);
        var retained = Assert.IsType<ControlOccurrenceAttested>(records[1].Event);
        var attestation = Assert.Single(winner.Value.Attestations);
        Assert.Equal(retained.OccurrenceId, occurrence.OccurrenceId);
        var winningMember = results[0].Result is { IsSuccess: true } ? source.OwnerMemberId : source.BackupMemberId;
        Assert.Equal(winningMember.ToString(), opened.OpenedBy.Id);
        var winningUser = results[0].Result is { IsSuccess: true } ? source.OwnerUserId : source.BackupUserId;
        Assert.All(records, record => Assert.Equal(winningUser.ToString(), record.Event.Metadata.Actor?.Subject));
        Assert.Equal(winningMember, attestation.RecorderMemberId);
        Assert.Equal(new OperatingHolder("member", winningMember), attestation.PerformedBy);
        Assert.Equal(results[0].Result is { IsSuccess: true } ? owner.Notes : backup.Notes, attestation.Notes);
        Assert.Equal(occurrence.OccurrenceId, retained.OccurrenceId);
        Assert.Equal(1, attestation.Version);
        var current = Assert.Single(population.Value.Items, item => item.OccurrenceId == occurrence.OccurrenceId);
        Assert.Equal("submitted", current.State);
        Assert.Equal(WireJson.Of(attestation), WireJson.Of(Assert.Single(current.Attestations)));
        var item = Assert.Single(queue.Value.Items);
        Assert.Equal(occurrence.OccurrenceId, item.SourceId);
        Assert.Equal(1, queue.Value.Counts.Total);
        Assert.Equal(queue.Value.Counts, replayed.Value.Counts);
        Assert.Equal(item.WorkItemId, Assert.Single(replayed.Value.Items).WorkItemId);
    }

    static async Task<(Result<ControlOccurrenceView>? Result, EventStreamConcurrencyException? Conflict)> SubmitAsync(IServiceProvider provider, Uuid actor,
        AttestControlOccurrence request)
    {
        await using var scope = provider.CreateAsyncScope();
        try
        {
            return (await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
                PersonalReadinessClosureTransportTests.Context(actor, "http"), CancellationToken.None), null);
        }
        catch (EventStreamConcurrencyException exception)
        {
            // The bus propagates OCC; the generated HTTP binding owns its conflict response.
            return (null, exception);
        }
    }

    sealed class CompetingAppendStore(IEventStore inner, EventStreamAddress target, ulong expectedPosition) : IEventStore
    {
        readonly TaskCompletionSource _bothPrepared = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int _arrivals;
        public int Arrivals => _arrivals;
        public ConcurrentQueue<ulong> ExpectedPositions { get; } = new();
        public ConcurrentQueue<int> BatchSizes { get; } = new();

        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            CancellationToken ct) => inner.ReadAsync(stream, fromOffset, ct);

        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            CancellationToken ct) => inner.ReadAsync(pattern, cursor, ct);

        public async ValueTask AppendAsync(EventStreamAddress stream, ulong expectedStreamPosition,
            IReadOnlyList<DomainEvent> events, CancellationToken ct = default)
        {
            if (stream == target && events.Any(value => value is ControlOccurrenceAttested))
            {
                Assert.Equal(expectedPosition, expectedStreamPosition);
                ExpectedPositions.Enqueue(expectedStreamPosition);
                BatchSizes.Enqueue(events.Count);
                if (Interlocked.Increment(ref _arrivals) == 2)
                    _bothPrepared.SetResult();
                // Both production commands have prepared their batches before either reaches the real store.
                await _bothPrepared.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            }
            await inner.AppendAsync(stream, expectedStreamPosition, events, ct);
        }
    }

    static PortiaApplicationProvider Compose(OperationsFixture source, IEventStore events, string cassieConnectionString)
    {
        return new PortiaApplicationProvider(builder =>
        {
            var services = builder.Services;
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = cassieConnectionString
            }).Build(), developerAuthentication: true);
            services.AddSingleton(events);
            services.AddSingleton<IDomainEventReader>((IDomainEventReader)events);
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton(source.Provider.GetRequiredService<IImmutableContentStore>());
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(source.Permissions));
            services.AddSingleton<IProgramResourceScopeResolver, TestProgramResourceScopeResolver>();
            services.AddSingleton<ITenantActivity, ActiveTenant>();
            services.AddSingleton<ITenantMembershipDirectoryReader, AlwaysMemberDirectory>();
        });
    }

    static async Task<Result<WorkQueueView>> ReviewWorkAsync(IServiceProvider provider, OperationsFixture source, Uuid actor)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new ListWork(source.TenantId, source.ProgramId, "mine", Search: "occurrence_review"),
            new RequestDispatchContext(ProgramManagementServices.Actor(actor), new DirectInvocation()), CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result;
    }

    static async Task ProjectAsync(PortiaApplicationProvider provider, Uuid tenantId) =>
        await provider.RunUntilIdleAsync(new TenantId(tenantId.ToString()), TestContext.Current.CancellationToken);
}

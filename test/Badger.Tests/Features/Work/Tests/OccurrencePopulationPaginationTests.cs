using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Extensions;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Incidents.Commands;
using Badger.Features.Operations.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
namespace Badger.Tests.Features.Work.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class OccurrencePopulationPaginationTests
{
    [Fact]
    public async Task ShouldPreserveOrderedPopulationGivenMaterializationBetweenLiveOffsetPages()
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var firstStart = today.AddDays(-28);
        await source.PlanAsync(cadence: new ControlCadence("recurring", "weekly", firstStart, 0),
            effectiveFrom: firstStart);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(source, now, database.ConnectionString);
        var before = await ListAsync(provider, source, 200);
        Assert.Null(before.NextCursor);
        Assert.Equal(17, before.Items.Length);
        Assert.Equal(Enumerable.Range(0, 17).Select(index => firstStart.AddDays(index * 7)),
            before.Items.Select(item => item.PeriodStart!.Value));
        Assert.All(before.Items, item => Assert.Equal("expected", item.Kind));
        var first = await ListAsync(provider, source, 2);
        Assert.Equal("2", first.NextCursor);
        var target = first.Items[0];
        Assert.Equal(0, target.Revision);
        var during = new List<ControlOccurrenceView>(first.Items);

        // Act
        var submitted = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.OwnerUserId,
            source.Attest(target, "not_applicable", [], "No changes in the review population."));
        var cursor = first.NextCursor;
        var cursors = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            Assert.NotNull(cursor);
            Assert.True(cursors.Add(cursor), "The public cursor must advance.");
            var next = await ListAsync(provider, source, 2, cursor);
            Assert.InRange(next.Items.Length, 1, 2);
            during.AddRange(next.Items);
            cursor = next.NextCursor;
        } while (cursor is not null);
        var fresh = await TraverseAsync(provider, source);
        await ProjectAsync(provider, source.TenantId);
        var review = await ReviewWorkAsync(provider, source, source.ReviewerUserId);
        await using var replayDatabase = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        await using var replayProvider = Compose(source, now, replayDatabase.ConnectionString);
        await ProjectAsync(replayProvider, source.TenantId);
        await ProjectAsync(replayProvider, source.TenantId);
        var replayedPopulation = await TraverseAsync(replayProvider, source);
        var replayedReview = await ReviewWorkAsync(replayProvider, source, source.ReviewerUserId);

        // Assert
        Assert.Null(cursor);
        Assert.Equal(before.Items.Select(item => item.OccurrenceId), during.Select(item => item.OccurrenceId));
        Assert.Equal(17, during.Select(item => item.OccurrenceId).Distinct().Count());
        Assert.Equal(during.Select(item => item.OccurrenceId), fresh.Select(item => item.OccurrenceId));
        Assert.Equal(fresh.Select(item => item.OccurrenceId), replayedPopulation.Select(item => item.OccurrenceId));
        var recorded = Assert.Single(fresh, item => item.OccurrenceId == target.OccurrenceId);
        Assert.Equal("submitted", recorded.State);
        Assert.Equal(target.OccurrenceId, submitted.Value.OccurrenceId);
        Assert.Equal(target.Kind, recorded.Kind);
        Assert.Equal(target.DueOn, recorded.DueOn);
        Assert.Equal(target.PeriodStart, recorded.PeriodStart);
        Assert.Equal(target.PeriodEnd, recorded.PeriodEnd);
        Assert.Equal(target.PlanVersionId, recorded.PlanVersionId);
        Assert.Equal(target.ControlVersionId, recorded.ControlVersionId);
        Assert.Equal(WireJson.Of(submitted.Value.Attestations[0]), WireJson.Of(Assert.Single(recorded.Attestations)));
        Assert.Single(fresh, item => item.State == "submitted");
        Assert.Equal(fresh.Select(item => (item.OccurrenceId, item.State, item.Revision)),
            replayedPopulation.Select(item => (item.OccurrenceId, item.State, item.Revision)));
        var work = Assert.Single(review.Value.Items);
        Assert.Equal(target.OccurrenceId, work.SourceId);
        Assert.Equal(1, review.Value.Counts.Total);
        Assert.Equal(review.Value.Counts, replayedReview.Value.Counts);
        Assert.Equal(work.WorkItemId, Assert.Single(replayedReview.Value.Items).WorkItemId);
    }

    static async Task<IReadOnlyList<ControlOccurrenceView>> TraverseAsync(IServiceProvider provider,
        OperationsFixture source)
    {
        var items = new List<ControlOccurrenceView>();
        string? cursor = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            var page = await ListAsync(provider, source, 2, cursor);
            items.AddRange(page.Items);
            cursor = page.NextCursor;
            if (cursor is not null)
                Assert.True(seen.Add(cursor), "The public cursor must advance.");
        } while (cursor is not null);
        return items;
    }

    static async Task<Page<ControlOccurrenceView>> ListAsync(IServiceProvider provider, OperationsFixture source,
        int limit, string? cursor = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new ListControlOccurrences(source.TenantId, source.ProgramId, source.ControlId, Limit: limit, Cursor: cursor),
            new RequestDispatchContext(ProgramManagementServices.Actor(source.ReviewerUserId), new DirectInvocation()),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value;
    }

    sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    static PortiaApplicationProvider Compose(OperationsFixture source, DateTimeOffset now, string cassieConnectionString)
    {
        var events = source.Provider.GetRequiredService<IEventStore>();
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
            services.AddSingleton<TimeProvider>(new FixedClock(now));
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

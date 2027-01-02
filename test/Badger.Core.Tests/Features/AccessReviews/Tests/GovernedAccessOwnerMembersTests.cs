using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class GovernedAccessOwnerMembersTests
{
    [Fact]
    public async Task ShouldReturnEveryLinkedMemberGivenAccessOwnerWithSeveralLinks()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        await PersonLinkProcess.LinkAsync(fixture.Provider, fixture.TenantId, fixture.ReviewerPersonId,
            fixture.ApproverUserId, TestContext.Current.CancellationToken);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var applicationId = Uuid.CreateVersion4();
        var sources = new GovernedAccessReviewSources(null!, null!, null!, null!, null!, null!,
            new OwnedApplications(fixture.ReviewerPersonId),
            new DeclaredReader(scope.ServiceProvider.GetRequiredService<IAggregateReader>()));

        // Act
        var members = await sources.AccessOwnerMembersAsync(fixture.TenantId, applicationId,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.True(members.IsSuccess, members.Error?.Message);
        Assert.Equal(new[] { fixture.ReviewerMemberId, fixture.ApproverMemberId }.Order(), members.Value.Order());
    }

    /// <summary>Supplies a declared application and reads every other owner from the store.</summary>
    sealed class DeclaredReader(IAggregateReader inner) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
            where TAggregate : Aggregate
        {
            if (aggregate is not DeclaredApplication application)
                return inner.HydrateAsync(aggregate, ct);
            Assert.True(application.Declare("Payroll", "Run payroll", null, Uuid.CreateVersion4(), "Manager",
                DateTimeOffset.UtcNow).IsSuccess);
            return ValueTask.FromResult(aggregate);
        }
    }

    sealed class OwnedApplications(Uuid ownerPersonId) : IApplicationDirectoryReader
    {
        public ValueTask<ApplicationView?> GetAsync(Uuid tenantId, Uuid applicationId, CancellationToken ct = default) =>
            ValueTask.FromResult<ApplicationView?>(new ApplicationView(tenantId, applicationId, 1, "Payroll", "Run payroll",
                null, "manual", "payroll", true, [], Uuid.CreateVersion4(), "Manager", DateTimeOffset.UtcNow)
            {
                AccessOwnerPersonId = ownerPersonId,
            });

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public ValueTask<Page<ApplicationView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<ApplicationRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid applicationId, long revision,
            CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<Page<ApplicationRevisionView>?> ListRevisionsAsync(Uuid tenantId, Uuid applicationId, int limit,
            string? cursor, CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<SystemInstanceView?> GetInstanceAsync(Uuid tenantId, Uuid instanceId,
            CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<Page<SystemInstanceView>> ListInstancesAsync(Uuid tenantId, Uuid applicationId, int limit,
            string? cursor, CancellationToken ct = default) => throw new NotSupportedException();
    }
}

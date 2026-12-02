using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Projections;
using Bdgrz.Compliance.Features.AccessControl.Readers;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Tests.Features.Criteria.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Events;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Tenants.Authorizers;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

public sealed class FitzAccessGrantDirectoryTests
{
    static readonly DateTimeOffset EffectiveFrom = new(2026, 9, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldPersistGrantHistoryAndOneRevisionPerFactGivenReplay()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var directory = new FitzAccessGrantDirectory(client, new EmptyEventReader());
        var tenantId = Uuid.CreateVersion4();
        var grantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var membershipEpisodeId = Uuid.CreateVersion4();
        var terms = new AccessGrantTerms(
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member, memberId),
            Uuid.CreateVersion4(),
            new AccessGrantScope(AccessGrantScopeKind.Program, Uuid.CreateVersion4()),
            new AccessGrantSource("manual", "request-123"),
            ActorReference.ForMember(memberId, "Organization Admin"),
            EffectiveFrom,
            null);
        var issued = new AccessGrantIssued(tenantId, grantId, terms, membershipEpisodeId);
        var revoked = new AccessGrantRevoked(tenantId, grantId,
            ActorReference.ForMember(memberId, "Organization Admin"), EffectiveFrom.AddMinutes(1));
        var identity = new CheckpointIdentity(AccessGrantProjectionKeys.Projector,
            EventStreamPattern.ForPattern(tenantId.ToString()));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(issued, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(issued, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(revoked, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(revoked, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var view = await directory.ListAsync(tenantId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, view.Revision);
        var grant = Assert.Single(view.Grants);
        Assert.Equal(terms, grant.Terms);
        Assert.Equal(ActorReference.ForMember(memberId, "Organization Admin"), grant.RevokedBy);
        Assert.Equal(revoked.RevokedAt, grant.RevokedAt);
        Assert.Equal(membershipEpisodeId,
            await directory.GetMembershipEpisodeIdAsync(tenantId, grantId, TestContext.Current.CancellationToken));
        Assert.Null(await directory.GetAsync(tenantId, Uuid.CreateVersion4(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldSeparateGrantsByTenantGivenIdenticalGrantId()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var directory = new FitzAccessGrantDirectory(client, new EmptyEventReader());
        var tenantA = Uuid.CreateVersion4();
        var tenantB = Uuid.CreateVersion4();
        var grantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var terms = new AccessGrantTerms(
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member, memberId),
            Uuid.CreateVersion4(),
            new AccessGrantScope(AccessGrantScopeKind.Organization, tenantA),
            new AccessGrantSource("manual", "request-123"),
            ActorReference.ForMember(memberId, "Organization Admin"),
            EffectiveFrom,
            null);
        var identity = new CheckpointIdentity(AccessGrantProjectionKeys.Projector,
            EventStreamPattern.ForPattern(tenantA.ToString()));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(new AccessGrantIssued(tenantA, grantId, terms), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var sameTenant = await directory.GetAsync(tenantA, grantId, TestContext.Current.CancellationToken);
        var otherTenant = await directory.GetAsync(tenantB, grantId, TestContext.Current.CancellationToken);
        var emptyTenant = await directory.ListAsync(tenantB, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(sameTenant);
        Assert.Equal(tenantA, sameTenant.TenantId);
        Assert.Null(otherTenant);
        Assert.Equal(0, emptyTenant.Revision);
        Assert.Empty(emptyTenant.Grants);
    }

    [Fact]
    public async Task ShouldFindCommittedRevocationAfterProjectionCheckpointGivenLaggingProjector()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var events = new InMemoryEventStore();
        var tenantId = Uuid.CreateVersion4();
        var grantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var pattern = EventStreamPattern.ForPattern(tenantId.ToString());
        var identity = new CheckpointIdentity(AccessGrantProjectionKeys.Projector, pattern);
        var directory = new FitzAccessGrantDirectory(client, events);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);

        DomainEvent revoked = new AccessGrantRevoked(tenantId, grantId,
            ActorReference.ForMember(memberId, "Organization Admin"), EffectiveFrom);
        revoked.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), grantId, 1,
            EffectiveFrom));
        await events.AppendAsync(new EventStreamAddress(tenantId.ToString(), "access-grants",
            grantId.ToString()), 0, [revoked], TestContext.Current.CancellationToken);

        // Act
        var pending = await directory.FindPendingRevocationsAsync(tenantId, new HashSet<Uuid> { grantId }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains(grantId, pending);
    }

    sealed class EmptyEventReader : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream,
            ulong fromVersion, [System.Runtime.CompilerServices.EnumeratorCancellation]
            CancellationToken ct = default)
        {
            await Task.CompletedTask;
            yield break;
        }

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern,
            EventCursor after, [System.Runtime.CompilerServices.EnumeratorCancellation]
            CancellationToken ct = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}

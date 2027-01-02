using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Badger.Tests.Hosting.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.UserIdentities.Services;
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
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Processes.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Projectors;
using Badger.Features.UserIdentities.Projections;
using Badger.Tests;
namespace Badger.Tests.Features.UserIdentities.Tests;

public sealed class UserIdentityObservationTests
{
    [Fact]
    public async Task ShouldRetainExactRegistrationProvenanceGivenAnAdmittedProfileAudit()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        await using var serializers = EventPersistenceFrameTests.Compose();
        var serializer = serializers.GetRequiredService<IDomainEventSerializer>();
        var context = Context();
        var identity = new UserIdentity("issuer", "subject");
        var userId = Uuid.CreateVersion4();
        Assert.True(identity.Register(userId, null).IsSuccess);
        await fixture.Repository.SaveAsync(identity, context, TestContext.Current.CancellationToken);
        var registration = Assert.IsType<UserIdentityRegistered>((await Records(fixture.Store))[0].Event);
        identity = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);

        // Act
        Assert.True(identity.ObserveAuthenticatedProfile("  Ada  ", DateTimeOffset.UtcNow).IsSuccess);
        await fixture.Repository.SaveAsync(identity, context, TestContext.Current.CancellationToken);
        var record = Assert.Single(await Records(fixture.Store), record => record.Event is UserIdentityProfileObserved);
        var observed = Assert.IsType<UserIdentityProfileObserved>(serializer.Deserialize(serializer.Serialize(record.Event)));

        // Assert
        Assert.Equal("Ada", observed.DisplayName);
        Assert.Equal(userId, observed.UserId);
        Assert.True(observed.Metadata.IsAudit);
        Assert.Equal(identity.Id, observed.Metadata.AggregateId);
        Assert.NotEqual(identity.Stream, record.Stream);
        Assert.Equal(0UL, record.ResourceOffset);
        Assert.Equal(identity.Id, observed.Source.IdentityId);
        Assert.Equal(registration.Metadata.EventId, observed.Source.EventId);
        Assert.Equal(1UL, observed.Source.Revision);
        Assert.Equal(0UL, observed.Source.Position);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(registration,
            ComplianceCoreJsonContext.Default.UserIdentityRegistered))), observed.Source.Sha256);
        Assert.Equal(context.CauseId, observed.Metadata.CausationId);
        Assert.Equal(context.ExecutionId, observed.Metadata.ExecutionId);
        Assert.Equal(registration.Metadata.Actor, observed.Metadata.Actor);
    }

    [Fact]
    public async Task ShouldPersistHistoricalAdmissionWithoutRestoringAuthorityGivenRevocationBeforeAuditAppend()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var context = Context();
        var identity = new UserIdentity("issuer", "subject");
        Assert.True(identity.Register(Uuid.CreateVersion4(), null).IsSuccess);
        await fixture.Repository.SaveAsync(identity, context, TestContext.Current.CancellationToken);
        var observation = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);
        Assert.True(observation.ObserveAuthenticatedProfile("Admitted before revocation", DateTimeOffset.UtcNow).IsSuccess);
        var retirement = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);

        // Act
        Assert.True(retirement.Revoke(Uuid.CreateVersion4(), DateTimeOffset.UtcNow).IsSuccess);
        await fixture.Repository.SaveAsync(retirement, context, TestContext.Current.CancellationToken);
        await fixture.Repository.SaveAsync(observation, context, TestContext.Current.CancellationToken);
        var current = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);
        var records = await Records(fixture.Store);
        var admitted = Assert.IsType<UserIdentityProfileObserved>(records[^1].Event);

        // Assert
        Assert.IsType<UserIdentityRevoked>(records[^2].Event);
        Assert.True(current.IsRevoked);
        Assert.False(current.Authenticate().IsSuccess);
        Assert.Equal(2UL, current.Version);
        Assert.Equal(2UL, current.CommittedStreamPosition);
        Assert.Equal(1UL, admitted.Metadata.AggregateVersion);
        Assert.Equal(1UL, admitted.Source.Revision);
        Assert.NotEqual(retirement.Stream, records[^1].Stream);
    }

    [Fact]
    public async Task ShouldRejectProfileAdmissionGivenRevocationAlreadyCommitted()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var context = Context();
        var identity = new UserIdentity("issuer", "subject");
        Assert.True(identity.Register(Uuid.CreateVersion4(), null).IsSuccess);
        Assert.True(identity.Revoke(Uuid.CreateVersion4(), DateTimeOffset.UtcNow).IsSuccess);
        await fixture.Repository.SaveAsync(identity, context, TestContext.Current.CancellationToken);
        var continuation = new UserIdentityContinuation(fixture.Repository);

        // Act
        var result = await continuation.ContinueAsync("issuer", "subject", null, null,
            context, CancellationToken.None, observeProfile: true, displayName: "Rejected");
        var records = await Records(fixture.Store);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Unauthorized, result.Error.Kind);
        Assert.Equal(2, records.Count);
        Assert.DoesNotContain(records, record => record.Event is UserIdentityProfileObserved);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldKeepAssociationAndReplayStableGivenUnknownProfileAppendOutcome(bool committed)
    {
        // Arrange
        var store = new InterruptedObservationStore(committed);
        await using var fixture = new StoreFixture(store);
        var context = Context();
        var identity = new UserIdentity("issuer", "subject");
        var continuation = new UserIdentityContinuation(fixture.Repository);

        // Act
        await Assert.ThrowsAsync<IOException>(() => continuation.ContinueAsync("issuer", "subject",
            null, null, context, CancellationToken.None, observeProfile: true, displayName: "Ada").AsTask());
        var retry = await continuation.ContinueAsync("issuer", "subject", null, null,
            context, CancellationToken.None, observeProfile: true, displayName: "Ada");
        var current = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);
        var records = await Records(store);

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.Equal(retry.Value.UserId, current.UserId);
        Assert.Equal(1UL, current.Version);
        Assert.Equal(1UL, current.CommittedStreamPosition);
        Assert.Single(records, record => record.Event is UserIdentityRegistered);
        Assert.Equal(committed ? 2 : 1, records.Count(record => record.Event is UserIdentityProfileObserved));
        Assert.All(records.Where(record => record.Event is UserIdentityProfileObserved), record =>
        {
            Assert.True(record.Event.Metadata.IsAudit);
            Assert.NotEqual(identity.Stream, record.Stream);
        });
    }

    [Fact]
    public async Task ShouldKeepNewerNameRemovalGivenAnEarlierAdmissionAppendsLate()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var context = Context();
        var identity = new UserIdentity("issuer", "subject");
        var userId = Uuid.CreateVersion4();
        Assert.True(identity.Register(userId, null).IsSuccess);
        await fixture.Repository.SaveAsync(identity, context, TestContext.Current.CancellationToken);
        var earlier = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);
        var later = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);
        var now = DateTimeOffset.UtcNow;
        Assert.True(earlier.ObserveAuthenticatedProfile("Old provider name", now).IsSuccess);
        Assert.True(later.ObserveAuthenticatedProfile(null, now.AddSeconds(1)).IsSuccess);
        var directory = new FitzPlatformUserDirectory(new InMemoryKvClient());
        await using var projector = ProjectionFixture(fixture.Store, directory);

        // Act
        await fixture.Repository.SaveAsync(later, context, TestContext.Current.CancellationToken);
        await fixture.Repository.SaveAsync(earlier, context, TestContext.Current.CancellationToken);
        await projector.RunProcessorUntilIdleAsync<PlatformUserDirectoryProjector>(
            ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(await directory.ReadAsync(userId, TestContext.Current.CancellationToken));
        Assert.True(await directory.ExistsAsync(userId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldKeepSamePresentationGivenEqualAdmissionTimesReplayedInEitherOrder()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var context = Context();
        var identity = new UserIdentity("issuer", "subject");
        var userId = Uuid.CreateVersion4();
        Assert.True(identity.Register(userId, null).IsSuccess);
        await fixture.Repository.SaveAsync(identity, context, TestContext.Current.CancellationToken);
        var earlier = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);
        var later = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);
        var now = DateTimeOffset.UtcNow;
        Assert.True(earlier.ObserveAuthenticatedProfile("Ada", now).IsSuccess);
        Assert.True(later.ObserveAuthenticatedProfile(null, now).IsSuccess);
        await fixture.Repository.SaveAsync(earlier, context, TestContext.Current.CancellationToken);
        await fixture.Repository.SaveAsync(later, context, TestContext.Current.CancellationToken);
        var records = await Records(fixture.Store);
        var registration = records[0].Event;
        var observations = records.Select(record => record.Event).OfType<UserIdentityProfileObserved>()
            .OrderBy(observed => observed.Metadata.EventId.ToString(), StringComparer.Ordinal).ToArray();
        var forward = new FitzPlatformUserDirectory(new InMemoryKvClient());
        var reverse = new FitzPlatformUserDirectory(new InMemoryKvClient());
        var checkpoint = new CheckpointIdentity("PlatformUserDirectoryV2",
            EventStreamPattern.ForPattern("bdgrz", "user-identities"));

        // Act
        await using (var batch = await forward.BeginAsync(new ProjectionBatchContext(checkpoint,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await forward.ApplyAsync(Assert.IsType<UserIdentityRegistered>(registration), TestContext.Current.CancellationToken);
            foreach (var observation in observations)
                await forward.ApplyAsync(observation, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        await using (var batch = await reverse.BeginAsync(new ProjectionBatchContext(checkpoint,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await reverse.ApplyAsync(Assert.IsType<UserIdentityRegistered>(registration), TestContext.Current.CancellationToken);
            foreach (var observation in observations.Reverse())
                await reverse.ApplyAsync(observation, TestContext.Current.CancellationToken);
            await reverse.ApplyAsync(observations[^1], TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Equal(observations[^1].DisplayName, await forward.ReadAsync(userId, TestContext.Current.CancellationToken));
        Assert.Equal(await forward.ReadAsync(userId, TestContext.Current.CancellationToken),
            await reverse.ReadAsync(userId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRebuildCurrentPresentationGivenRegistrationAndAuditSessionsShareASourceCursor()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var context = Context();
        var continuation = new UserIdentityContinuation(fixture.Repository);
        var first = await continuation.ContinueAsync("issuer", "subject", null, null, context,
            CancellationToken.None, observeProfile: true, displayName: "Ada");
        Assert.True(first.IsSuccess);
        var directory = new FitzPlatformUserDirectory(new InMemoryKvClient());
        await using var projector = ProjectionFixture(fixture.Store, directory);
        var firstCheckpoint = await projector.RunProcessorUntilIdleAsync<PlatformUserDirectoryProjector>(
            ct: TestContext.Current.CancellationToken);

        // Act
        Assert.True((await continuation.ContinueAsync("issuer", "subject", null, null, context,
            CancellationToken.None, observeProfile: true, displayName: "Ada King")).IsSuccess);
        var secondCheckpoint = await projector.RunProcessorUntilIdleAsync<PlatformUserDirectoryProjector>(
            ct: TestContext.Current.CancellationToken);
        var renamed = await directory.ReadAsync(first.Value.UserId, TestContext.Current.CancellationToken);
        Assert.True((await continuation.ContinueAsync("issuer", "subject", null, null, context,
            CancellationToken.None, observeProfile: true, displayName: null)).IsSuccess);
        var finalCheckpoint = await projector.RunProcessorUntilIdleAsync<PlatformUserDirectoryProjector>(
            ct: TestContext.Current.CancellationToken);
        var rebuilt = new FitzPlatformUserDirectory(new InMemoryKvClient());
        await using var rebuiltProjector = ProjectionFixture(fixture.Store, rebuilt);
        var rebuiltCheckpoint = await rebuiltProjector.RunProcessorUntilIdleAsync<PlatformUserDirectoryProjector>(
            ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEqual(firstCheckpoint, secondCheckpoint);
        Assert.Equal("Ada King", renamed);
        Assert.Equal(finalCheckpoint, rebuiltCheckpoint);
        Assert.Equal(finalCheckpoint,
            await projector.RunProcessorUntilIdleAsync<PlatformUserDirectoryProjector>(
                ct: TestContext.Current.CancellationToken));
        Assert.Null(await directory.ReadAsync(first.Value.UserId, TestContext.Current.CancellationToken));
        Assert.Null(await rebuilt.ReadAsync(first.Value.UserId, TestContext.Current.CancellationToken));
        Assert.True(await directory.ExistsAsync(first.Value.UserId, TestContext.Current.CancellationToken));
        Assert.True(await rebuilt.ExistsAsync(first.Value.UserId, TestContext.Current.CancellationToken));
    }

    static PortiaApplicationProvider ProjectionFixture(IEventStore events,
        IPlatformUserDirectoryProjection projection)
    {
        var identity = new CheckpointIdentity("PlatformUserDirectoryV2",
            EventStreamPattern.ForPattern("bdgrz", "user-identities"));
        return new PortiaApplicationProvider(builder =>
        {
            builder.Services.AddSingleton(events);
            builder.Services.AddSingleton<IDomainEventReader>((IDomainEventReader)events);
            builder.Services.AddScoped(_ => projection);
            builder.AddProjector<PlatformUserDirectoryProjector, IPlatformUserDirectoryProjection>(identity);
        });
    }

    static RequestContext<ContinueWithOidcProvider> Context() => new(new ContinueWithOidcProvider(),
        new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "issuer"), new Claim("sub", "subject")], "oidc")));

    static async Task<List<DomainEventRecord>> Records(IEventStore store)
    {
        var records = new List<DomainEventRecord>();
        await foreach (var record in store.ReadAsync(EventStreamPattern.ForPattern("bdgrz", "user-identities"),
                           EventCursor.Start, CancellationToken.None))
            records.Add(record);
        return records;
    }

    sealed class InterruptedObservationStore(bool commitBeforeFailure) : IEventStore
    {
        readonly InMemoryEventStore _inner = new();
        bool _interrupted;
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            CancellationToken ct) => _inner.ReadAsync(stream, fromOffset, ct);
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            CancellationToken ct) => _inner.ReadAsync(pattern, cursor, ct);
        public async ValueTask AppendAsync(EventStreamAddress stream, ulong expectedStreamPosition,
            IReadOnlyList<DomainEvent> events, CancellationToken ct = default)
        {
            if (!_interrupted && events.Any(ev => ev is UserIdentityProfileObserved))
            {
                _interrupted = true;
                if (commitBeforeFailure)
                    await _inner.AppendAsync(stream, expectedStreamPosition, events, ct);
                throw new IOException("Profile audit outcome is unknown.");
            }
            await _inner.AppendAsync(stream, expectedStreamPosition, events, ct);
        }
    }
}

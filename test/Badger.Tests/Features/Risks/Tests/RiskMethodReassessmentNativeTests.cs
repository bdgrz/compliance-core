using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Risks.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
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
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Evidence.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Reactors;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskMethodReassessmentNativeTests
{
    [Fact]
    public async Task ShouldSkipReassessmentGivenVerifiedFirstMethodPublication()
    {
        // Arrange
        await using var fixture = await RiskMethodPublicationTests.Fixture.CreateAsync();
        Assert.True((await fixture.Handler.HandleAsync(fixture.Context(fixture.Request(0, 12)), CancellationToken.None)).IsSuccess);
        var owner = await fixture.Reader.HydrateAsync(new RiskMethod(fixture.Tenant, fixture.Program), TestContext.Current.CancellationToken);
        var reactor = await ReactorAsync(fixture);

        // Act
        await reactor.HandleAsync(new Context(owner.Latest!, owner.Stream), CancellationToken.None);

        // Assert
        Assert.Equal(1, owner.PublishedVersion);
        Assert.Equal(nameof(RiskMethodReassessmentReactor), reactor.GetType().Name);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRefuseForgedTriggerGivenSamePublicationEventIdentity(bool wrongBody)
    {
        // Arrange
        await using var fixture = await RiskMethodPublicationTests.Fixture.CreateAsync();
        Assert.True((await fixture.Handler.HandleAsync(fixture.Context(fixture.Request(0, 12)), CancellationToken.None)).IsSuccess);
        var owner = await fixture.Reader.HydrateAsync(new RiskMethod(fixture.Tenant, fixture.Program), TestContext.Current.CancellationToken);
        var original = owner.Latest!;
        var forged = original with { PublishedVersion = wrongBody ? 2 : original.PublishedVersion };
        forged.AttachMetadata(wrongBody ? original.Metadata : original.Metadata with { OccurredOn = original.Metadata.OccurredOn.AddHours(1) });
        var reactor = await ReactorAsync(fixture);

        // Act
        var failure = await Assert.ThrowsAsync<ImmutableContentIntegrityException>(() =>
            reactor.HandleAsync(new Context(forged, owner.Stream), CancellationToken.None).AsTask());

        // Assert
        Assert.NotEmpty(failure.Message);
        Assert.Equal(original.Metadata.EventId, (await fixture.Reader.HydrateAsync(new RiskMethod(fixture.Tenant, fixture.Program), TestContext.Current.CancellationToken)).Latest!.Metadata.EventId);
    }

    static async Task<RiskMethodReassessmentReactor> ReactorAsync(RiskMethodPublicationTests.Fixture fixture)
    {
        var directory = new EmptyRisks();
        var reactor = new RiskMethodReassessmentReactor(fixture.Bus, fixture.Reader,
            directory, new RiskDraftListReadConsistency(directory, fixture.Events),
            new RiskMethodReader(fixture.Reader, fixture.Events, fixture.Content));
        await new ReactorScenario(new TenantId(fixture.Tenant.ToString())).RunAsync(reactor);
        return reactor;
    }

    sealed class Context(RiskMethodVersionPublished trigger, EventStreamAddress stream) : IReactorContext<RiskMethodVersionPublished>
    {
        public RiskMethodVersionPublished Trigger { get; } = trigger;
        public DomainEventRecord Source { get; } = new(stream, trigger, 0, EventCursor.Start);
        public ClaimsPrincipal Actor { get; } = RequestActor.System;
        public Uuid ExecutionId { get; } = Uuid.CreateVersion4();
        public Uuid CorrelationId { get; } = Uuid.CreateVersion4();
        public Uuid CauseId => Trigger.Metadata.EventId;
        public DateTimeOffset StartedAt => Trigger.Operation.AcceptedAt;
        public Uuid CreateEffectId(string effectName) => ReactorEffectIds.Create(Source, effectName);
    }

    sealed class EmptyRisks : IRiskDraftDirectoryReader
    {
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenant, CancellationToken ct = default) => ValueTask.FromResult(ProjectionCheckpoint.Start);
        public ValueTask<RiskDraftView?> GetAsync(Uuid tenant, Uuid risk, CancellationToken ct = default) => ValueTask.FromResult<RiskDraftView?>(null);
        public ValueTask<Page<RiskDraftView>> ListProgramAsync(Uuid tenant, Uuid program, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<RiskDraftView>([], null));
        public ValueTask<RiskDraftRevisionView?> GetRevisionAsync(Uuid tenant, Uuid risk, long revision, CancellationToken ct = default) =>
            ValueTask.FromResult<RiskDraftRevisionView?>(null);
    }
}

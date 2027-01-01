using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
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
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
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
using Badger.Features.Content.Persistence;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.Handlers;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Tests.Features.Operations.Tests;

public sealed class ControlOccurrenceFanOutTests
{
    [Fact]
    public async Task ShouldMaterializeEverySelectedOccurrenceOnceGivenFanOut()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);

        // Act
        var run = await fixture.Host.RunFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var rerun = await fixture.Host.RunFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var opened = await OpenedAsync(fixture, selected);

        // Assert
        Assert.Equal(ProcessState.Completed, run.State);
        Assert.Equal(ProcessState.Completed, rerun.State);
        Assert.Equal(4, opened.Count);
        Assert.All(opened, fact =>
        {
            Assert.Equal(ControlOperationStates.Expected, fact.Kind);
            Assert.Equal(1, fact.Revision);
            Assert.Equal(selected.Operation.RootOperationId, fact.Operation.RootOperationId);
            Assert.Equal(selected.Metadata!.EventId, fact.Operation.CausationEventId);
            Assert.Null(fact.FirstResponse);
        });
        var coverage = await CoverageAsync(fixture, period);
        Assert.True(coverage.IsComplete);
        Assert.Equal(4, coverage.Materialized.Count);
    }

    [Fact]
    public async Task ShouldStartFanOutFromCommittedSelectionGivenRootReactor()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);

        // Act
        await fixture.Host.ReactFanOutAsync(fixture.StreamOf(period));
        await fixture.Host.ReactFanOutAsync(fixture.StreamOf(period));
        var record = await fixture.Host.Records.ReadAsync(await fixture.Host.FanOutKeyOf(fixture.TenantId,
            selected.Operation.RootOperationId), TestContext.Current.CancellationToken);
        var opened = await OpenedAsync(fixture, selected);

        // Assert
        Assert.Equal(ProcessState.Completed, record!.State);
        Assert.Equal(4, record.Targets.Count);
        Assert.Equal(selected.CreationIntentManifest, record.Intent);
        Assert.Equal(4, opened.Count);
    }

    [Fact]
    public async Task ShouldResumeWithoutDuplicateOccurrencesGivenCrashAfterSomeReceivers()
    {
        // Arrange
        var crash = new CrashAfterReplaces();
        await using var fixture = new TypeIIRangeFixture(crash.Wrap);
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);
        var record = await fixture.Host.StartFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        crash.ArmAfterReplaceCount(4);

        // Act
        var crashed = await Record.ExceptionAsync(() => fixture.Host.RunFanOutAsync(fixture.TenantId,
            fixture.ProgramId, period, selected));
        var partial = await OpenedAsync(fixture, selected);
        var interrupted = await fixture.Host.Records.ReadAsync(record.Key, TestContext.Current.CancellationToken);
        crash.Disarm();
        var resumed = await fixture.Host.RunFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var opened = await OpenedAsync(fixture, selected);

        // Assert
        Assert.IsType<InvalidOperationException>(crashed);
        Assert.InRange(partial.Count, 1, 3);
        Assert.NotEqual(ProcessState.Completed, interrupted!.State);
        Assert.Equal(ProcessState.Completed, resumed.State);
        Assert.Equal(4, opened.Count);
        Assert.Equal(opened.Select(fact => fact.OccurrenceId).Distinct().Count(), opened.Count);
        foreach (var fact in partial)
            Assert.Contains(opened, final => final.Metadata!.EventId == fact.Metadata!.EventId);
    }

    [Fact]
    public async Task ShouldReturnOriginalFactGivenSecondGeneratorSelectingSameWindow()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);
        var record = await fixture.Host.StartFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var target = record.Targets[0];
        var first = await fixture.Host.FanOutStepAsync(record, target);
        var applied = await fixture.Host.SendAsync(first);
        var second = first with { CommandId = Uuid.CreateVersion4() };

        // Act
        var other = await fixture.Host.SendAsync(second);
        var replay = await fixture.Host.SendAsync(first);
        var opened = await OpenedAsync(fixture, selected);

        // Assert
        var original = Assert.IsType<ReceiverOutcome.Applied>(applied.Value).Fact;
        Assert.Equal(original, Assert.IsType<ReceiverOutcome.Replayed>(other.Value).Fact);
        Assert.Equal(original, Assert.IsType<ReceiverOutcome.Replayed>(replay.Value).Fact);
        Assert.Single(opened);
        Assert.Equal(Uuid.Parse(target, System.Globalization.CultureInfo.InvariantCulture), opened[0].OccurrenceId);
    }

    [Fact]
    public async Task ShouldConflictGivenChangedFrozenTermsForSameWindow()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);
        var record = await fixture.Host.StartFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var command = await fixture.Host.FanOutStepAsync(record, record.Targets[0]);
        var frozen = await fixture.Host.Content.ReadJsonAsync<ControlOccurrenceCreationIntent>(
            fixture.TenantId.ToString(), command.Intent, TestContext.Current.CancellationToken);
        var changed = frozen with { Owner = new OperatingHolder("member", Uuid.CreateVersion4()) };
        var changedRef = await fixture.Host.Content.WriteJsonAsync(fixture.TenantId.ToString(), Uuid.CreateVersion4(),
            ControlOccurrenceCreationIntent.Schema, changed, TestContext.Current.CancellationToken);

        // Act
        var forged = await fixture.Host.SendAsync(command with { Intent = changedRef });
        var opened = await OpenedAsync(fixture, selected);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, forged.Error?.Kind);
        Assert.False(forged.Error!.IsTransient);
        Assert.Empty(opened);
        Assert.False(SameTerms(frozen, changed));
    }

    [Fact]
    public async Task ShouldNotMaterializeGivenSourceThatIsNotTheSelection()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);
        var record = await fixture.Host.StartFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var command = await fixture.Host.FanOutStepAsync(record, record.Targets[0]);
        var missing = new NativeFactReference(command.Source.Stream, Uuid.CreateVersion4(), 2);

        // Act
        var unseen = await fixture.Host.SendAsync(command with { Source = missing });
        var wrongPeriod = await fixture.Host.SendAsync(command with
        {
            Source = command.Source with { AggregateVersion = command.Source.AggregateVersion + 1 },
        });

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, unseen.Error?.Kind);
        Assert.True(unseen.Error!.IsTransient);
        Assert.False(wrongPeriod.IsSuccess);
        Assert.Empty(await OpenedAsync(fixture, selected));
    }

    [Fact]
    public async Task ShouldRetainCompleteManifestGivenMoreSelectionsThanOldEventCap()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var content = fixture.Host.Content;
        var realm = fixture.TenantId.ToString();
        var intent = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), ControlOccurrenceCreationIntent.Schema,
            new ControlOccurrenceCreationIntent(new DurableIntentHeader(Uuid.CreateVersion4(),
                    new EventStreamAddress(realm, "a", "b"), new EventStreamAddress(realm, "a", "b"),
                    new EventStreamAddress(realm, "a", "b"),
                    Badger.Features.AccessControl.Models.ActorReference.ForMember(Uuid.CreateVersion4(), "x"),
                    "initial", null, new string('a', 64), DateTimeOffset.UtcNow), fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, Uuid.CreateVersion4(), new ControlCalendarWindow(fixture.FirstStart, fixture.FirstEnd),
                Uuid.CreateVersion4(), new NativeFactReference(new EventStreamAddress(realm, "a", "b"),
                    Uuid.CreateVersion4(), 1), new OperatingHolder("member", fixture.OwnerMemberId), null,
                fixture.ReviewerMemberId, "recurring_schedule", DateTimeOffset.UtcNow), TestContext.Current.CancellationToken);
        var selections = Enumerable.Range(0, 5000).Select(_ => new ControlOccurrenceSelection(Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), intent)).ToArray();

        // Act
        var reference = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(),
            ControlOccurrenceSelectionManifest.Schema, new ControlOccurrenceSelectionManifest(selections), TestContext.Current.CancellationToken);
        var read = await content.ReadJsonAsync<ControlOccurrenceSelectionManifest>(realm, reference, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(5000, read.Selections.Count);
        Assert.Equal(selections.Select(selection => selection.OccurrenceId),
            read.Selections.Select(selection => selection.OccurrenceId));
    }

    [Fact]
    public async Task ShouldDefineUnorderedPerTargetMaterializationGivenFanOutDefinition()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();

        // Act
        var definition = fixture.Host.FanOutDefinition;

        // Assert
        Assert.False(definition.Ordered);
        Assert.Equal([nameof(DueControlOccurrencesGenerated)], definition.RootSourceEvents);
        var stage = Assert.Single(definition.Stages);
        Assert.Equal("materialize", stage.Stage);
        Assert.True(stage.IsPerTarget);
        Assert.Equal([nameof(MaterializeControlOccurrence)], stage.Receivers);
        Assert.Empty(definition.Abort);
    }

    [Fact]
    public void ShouldDeriveOneIdentityPerControlAndBusinessWindowGivenAnyGeneratorOrTrigger()
    {
        // Arrange
        var (tenant, program, control) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var window = new ControlCalendarWindow(new DateOnly(2026, 10, 1), new DateOnly(2027, 1, 1));

        // Act
        var first = ControlOccurrenceIdentity.Of(tenant, program, control, window);
        var again = ControlOccurrenceIdentity.Of(tenant, program, control, window with { });
        var shifted = ControlOccurrenceIdentity.Of(tenant, program, control,
            new ControlCalendarWindow(window.From, window.UntilExclusive.AddDays(1)));
        var otherControl = ControlOccurrenceIdentity.Of(tenant, program, Uuid.CreateVersion4(), window);
        var eventWindow = ControlOccurrenceIdentity.Of(tenant, program, control, new ControlEventWindow("release", "4.2"));

        // Assert
        Assert.Equal(first, again);
        Assert.NotEqual(first, shifted);
        Assert.NotEqual(first, otherControl);
        Assert.NotEqual(first, eventWindow);
        Assert.False(new ControlCalendarWindow(window.From, window.From).IsValid);
        Assert.False(new ControlEventWindow(" release", "4.2").IsValid);
    }

    [Fact]
    public async Task ShouldReplayOriginalMaterializationGivenArchivedPlanBodyUnavailableAfterAcceptance()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);
        var completed = await fixture.Host.RunFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var target = completed.Targets[0];
        var command = await fixture.Host.FanOutStepAsync(completed, target);
        var plan = await fixture.Host.Reader.HydrateAsync(new ControlOperatingPlan(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId), TestContext.Current.CancellationToken);
        var proposed = (await ControlOperatingPlanHistory.ReadAsync(fixture.Host.Events, plan, TestContext.Current.CancellationToken))
            .OfType<ControlOperatingPlanProposed>().Single();
        var failed = new FaultedOperatingContent(fixture.Host.Content, proposed.PlanContent.ContentId, true);
        var handler = new MaterializeControlOccurrenceHandler(fixture.Host.Reader, fixture.Host.Events,
            fixture.Host.Executor, failed, fixture.Clock);
        var before = await fixture.Host.Reader.HydrateAsync(new ControlOccurrence(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId, command.OccurrenceId), TestContext.Current.CancellationToken);

        // Act
        var replay = await handler.HandleAsync(new Cntryl.Portia.RequestContext<MaterializeControlOccurrence>(command,
            new RequestDispatchContext(RequestActor.System)), CancellationToken.None);
        var retained = await fixture.Host.Reader.HydrateAsync(new ControlOccurrence(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId, command.OccurrenceId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(NativeFactReference.Of(before.Stream, before.Opened!), Assert.IsType<ReceiverOutcome.Replayed>(replay.Value).Fact);
        Assert.Equal(0, failed.SelectedReads);
        Assert.Equal(before.CommittedStreamPosition, retained.CommittedStreamPosition);
    }

    [Theory]
    [InlineData("intent", true)]
    [InlineData("intent", false)]
    [InlineData("selection", true)]
    [InlineData("selection", false)]
    [InlineData("plan", true)]
    [InlineData("plan", false)]
    public async Task ShouldClassifyMaterializationSourceFailureWithoutAppendGivenMissingOrCorruptFrozenBytes(string source, bool unavailable)
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);
        var record = await fixture.Host.StartFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var command = await fixture.Host.FanOutStepAsync(record, record.Targets[0]);
        var plan = await fixture.Host.Reader.HydrateAsync(new ControlOperatingPlan(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId), TestContext.Current.CancellationToken);
        var proposal = (await ControlOperatingPlanHistory.ReadAsync(fixture.Host.Events, plan, TestContext.Current.CancellationToken))
            .OfType<ControlOperatingPlanProposed>().Single();
        var id = source switch
        {
            "intent" => command.Intent.ContentId,
            "selection" => selected.CreationIntentManifest.ContentId,
            _ => proposal.PlanContent.ContentId,
        };
        var failed = new FaultedOperatingContent(fixture.Host.Content, id, unavailable);
        var handler = new MaterializeControlOccurrenceHandler(fixture.Host.Reader, fixture.Host.Events,
            fixture.Host.Executor, failed, fixture.Clock);

        // Act
        var result = await handler.HandleAsync(new Cntryl.Portia.RequestContext<MaterializeControlOccurrence>(command,
            new RequestDispatchContext(RequestActor.System)), CancellationToken.None);
        var retained = await fixture.Host.Reader.HydrateAsync(new ControlOccurrence(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId, command.OccurrenceId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
        Assert.Equal(0, retained.Revision);
        Assert.Equal(0UL, retained.CommittedStreamPosition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldKeepPendingOnlyForUnavailableContentGivenFanOutReceiverFactory(bool unavailable)
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var (period, _) = await StartAsync(fixture);
        var selected = await SelectAllAsync(fixture, period);
        var record = await fixture.Host.StartFanOutAsync(fixture.TenantId, fixture.ProgramId, period, selected);
        var failed = new FaultedOperatingContent(fixture.Host.Content, record.Intent.ContentId, unavailable);
        var services = new ReplacedContent(fixture.Host.Services, failed);
        var step = new ProcessStep(record, ControlOccurrenceFanOut.Materialize, nameof(MaterializeControlOccurrence),
            record.Targets[0], Uuid.CreateVersion4());

        // Act
        var failure = await Record.ExceptionAsync(async () => await fixture.Host.FanOutDefinition.CreateReceiver(step,
            services, CancellationToken.None));

        // Assert
        Assert.IsAssignableFrom<ImmutableContentIntegrityException>(failure);
        Assert.Equal(unavailable, failure is ImmutableContentUnavailableException);
    }

    sealed class FaultedOperatingContent(IImmutableContentStore inner, Uuid selected, bool unavailable) : IImmutableContentStore
    {
        public int SelectedReads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, id, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            if (reference.ContentId != selected)
                return inner.ReadVerifiedAsync(realm, reference, ct);
            SelectedReads++;
            throw (unavailable ? new ImmutableContentUnavailableException("The exact selected source is unavailable.")
                : new ImmutableContentIntegrityException("The exact selected source is corrupt."));
        }
    }

    sealed class ReplacedContent(IServiceProvider inner, IImmutableContentStore content) : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == typeof(IImmutableContentStore) ? content : inner.GetService(serviceType);
    }

    static async Task<(Uuid Period, ControlOperatingPlanView Plan)> StartAsync(TypeIIRangeFixture fixture)
    {
        var period = await fixture.StartPeriodAsync();
        return (period, await fixture.SeedOperatingPlanAsync());
    }

    static GenerateDueControlOccurrences Request(TypeIIRangeFixture fixture, Uuid period, string key) =>
        new(fixture.TenantId, fixture.ProgramId, period, fixture.FirstEnd, key);

    static ValueTask<Result<UnitResult>> Generate(TypeIIRangeFixture fixture, GenerateDueControlOccurrences request) =>
        fixture.Host.GenerateHandler(fixture.Clock).HandleAsync(fixture.Context(request), CancellationToken.None);

    static async Task<DueControlOccurrencesGenerated> SelectAllAsync(TypeIIRangeFixture fixture, Uuid period)
    {
        var generated = await Generate(fixture, Request(fixture, period, "generation-001"));
        Assert.True(generated.IsSuccess, generated.Error?.Message);
        return Assert.Single(await fixture.Host.EventsAsync<DueControlOccurrencesGenerated>(fixture.StreamOf(period)));
    }

    static async Task<List<ControlOccurrenceOpened>> OpenedAsync(TypeIIRangeFixture fixture,
        DueControlOccurrencesGenerated selected)
    {
        var manifest = await fixture.Host.Content.ReadJsonAsync<ControlOccurrenceSelectionManifest>(
            fixture.TenantId.ToString(), selected.CreationIntentManifest);
        var opened = new List<ControlOccurrenceOpened>();
        foreach (var selection in manifest.Selections)
            opened.AddRange(await fixture.Host.EventsAsync<ControlOccurrenceOpened>(new ControlOccurrence(
                fixture.TenantId, fixture.ProgramId, fixture.ControlId, selection.OccurrenceId).Stream));
        return opened;
    }

    static async Task<TypeIIOccurrenceCoverageProof> CoverageAsync(TypeIIRangeFixture fixture, Uuid period)
    {
        await using var scope = fixture.Host.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        return await services.GetRequiredService<TypeIIOccurrenceCoverage>().ProveAsync(
            await fixture.PeriodAsync(period), CancellationToken.None);
    }

    static bool SameTerms(ControlOccurrenceCreationIntent left, ControlOccurrenceCreationIntent right) =>
        left.SameTermsAs(right);

    sealed class CrashAfterReplaces
    {
        int _remaining = int.MaxValue;

        public void ArmAfterReplaceCount(int successfulReplacesBeforeCrash) => _remaining = successfulReplacesBeforeCrash;

        public void Disarm() => _remaining = int.MaxValue;

        public IProcessRecordStore Wrap(IProcessRecordStore inner) => new Decorator(inner, this);

        sealed class Decorator(IProcessRecordStore inner, CrashAfterReplaces owner) : IProcessRecordStore
        {
            public Task<ProcessRecord?> ReadAsync(ProcessKey key, CancellationToken ct = default) => inner.ReadAsync(key, ct);

            public Task<ProcessRecord> CreateIfAbsentAsync(ProcessRecord record, CancellationToken ct = default) =>
                inner.CreateIfAbsentAsync(record, ct);

            public Task<ProcessRecord> ReplaceAsync(ProcessRecord record, long expectedVersion, CancellationToken ct = default)
            {
                if (owner._remaining-- == 0)
                    throw new InvalidOperationException("Worker crashed before the CAS.");
                return inner.ReplaceAsync(record, expectedVersion, ct);
            }

            public Task<IReadOnlyList<ProcessKey>> ScanPendingAsync(string processKind, DateTimeOffset dueBefore, int limit,
                CancellationToken ct = default) => inner.ScanPendingAsync(processKind, dueBefore, limit, ct);
        }
    }
}

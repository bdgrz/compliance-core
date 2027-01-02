using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.Kernel.Services;
using Badger.Features.Content.Persistence;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Handlers;
using Badger.Features.MethodologyTemplates.Reactors;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Tests.Testing;

namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class MethodologyTemplateEntryReactionTests
{
    [Fact]
    public async Task ShouldRecordOneReasonedRefusalWithoutDestinationDispatchGivenSourceEntryLacksBusinessPayload()
    {
        // Arrange
        await using var source = new MethodologyTemplateScenario(DateTimeOffset.UnixEpoch);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        IReadOnlyList<MethodologyTemplateRecordContent> entries = [new("policy", "policy", "Policy", "Reusable policy", [])];
        var snapshot = await source.Content.WriteJsonAsync(MethodologyTemplate.Realm, Uuid.CreateVersion4(),
            MethodologyTemplateDraft.EntriesSchema, entries, CancellationToken.None);
        var application = new TemplateApplication(tenant, program, template, true);
        var applicationCommand = Uuid.CreateVersion4();
        Assert.True(application.ApplyVersion(applicationCommand, 1, Uuid.CreateVersion4(),
            new NativeFactReference(new MethodologyTemplate(template).Stream, Uuid.CreateVersion4(), 3), 2,
            snapshot, ["policy"], []).IsSuccess);
        await source.Writer.SaveAsync(application, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        DomainEventRecord? committed = null;
        await foreach (var item in source.Events.ReadAsync(application.Stream, 0))
            if (item.Event is MethodologyTemplateAppliedV4)
                committed = item;
        Assert.NotNull(committed);
        var child = new TemplateVersionApplication(tenant, program, template, 1);
        Assert.True(child.Open(committed.Event.Metadata.EventId, ["policy"], applicationCommand).IsSuccess);
        await source.Writer.SaveAsync(child, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var request = new ApplyMethodologyTemplateEntry(tenant, program, template, 1, "policy",
            NativeFactReference.Of(committed.Stream, committed.Event), committed.ResourceOffset,
            Uuid.CreateVersion5(committed.Event.Metadata.EventId, "apply-template-entry:policy"));
        var handler = new ApplyMethodologyTemplateEntryHandler(source.Executor, source.Reader,
            new EventStoreSourceFactResolver(source.Events), source.Content, null!, null!, null!);

        // Act
        var refused = await handler.HandleAsync(new RequestContext<ApplyMethodologyTemplateEntry>(request, RequestActor.System), CancellationToken.None);
        var repeated = await handler.HandleAsync(new RequestContext<ApplyMethodologyTemplateEntry>(request, RequestActor.System), CancellationToken.None);
        var owner = await source.Reader.HydrateAsync(new TemplateVersionApplication(tenant, program, template, 1), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(refused.IsSuccess, refused.Error?.Message);
        Assert.True(repeated.IsSuccess, repeated.Error?.Message);
        Assert.True(owner.IsCompleted);
        Assert.Equal(new TemplateApplicationOutcomeCounts(0, 0, 1), owner.Counts);
        Assert.Equal("refused", owner.OutcomeFor("policy")!.Outcome);
        Assert.NotEmpty(owner.OutcomeFor("policy")!.RefusalReason!);
    }

    [Fact]
    public async Task ShouldRejectAssertedOutcomeWithoutFactGivenCanonicalVersionApplication()
    {
        // Arrange
        await using var source = new MethodologyTemplateScenario(DateTimeOffset.UnixEpoch);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        var application = Uuid.CreateVersion4();
        var child = new TemplateVersionApplication(tenant, program, template, 1);
        Assert.True(child.Open(application, ["entry"], Uuid.CreateVersion4()).IsSuccess);
        await source.Writer.SaveAsync(child, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var request = new RecordTemplateEntryOutcome(tenant, program, template, 1, application,
            new TemplateEntryOutcome("entry", "created", Uuid.CreateVersion4(), null),
            Uuid.CreateVersion5(application, "template-entry-outcome:entry"));

        // Act
        var result = await new RecordTemplateEntryOutcomeHandler(source.Executor).HandleAsync(
            new RequestContext<RecordTemplateEntryOutcome>(request, RequestActor.System), CancellationToken.None);
        var owner = await source.Reader.HydrateAsync(new TemplateVersionApplication(tenant, program, template, 1), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error.Kind);
        Assert.False(owner.IsCompleted);
        Assert.Null(owner.OutcomeFor("entry"));
    }

    [Fact]
    public async Task ShouldMapEachPlannedEntryToStableCommandAndRetainCheckpointGivenDestinationRetry()
    {
        // Arrange
        await using var source = new MethodologyTemplateScenario(DateTimeOffset.UnixEpoch);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        var owner = new TemplateApplication(tenant, program, template, true);
        var publication = new NativeFactReference(new MethodologyTemplate(template).Stream, Uuid.CreateVersion4(), 3);
        var entries = new ImmutableContentRef(Uuid.CreateVersion4(), ContentDigest.Sha256("[]"u8), 2,
            "application/json", MethodologyTemplateDraft.EntriesSchema);
        var earlier = Uuid.CreateVersion4();
        Assert.True(owner.ApplyVersion(earlier, 1, Uuid.CreateVersion4(), publication, 2, entries,
            ["changed-policy"], []).IsSuccess);
        Assert.True(owner.CompleteVersion(earlier, 1, new TemplateApplicationOutcomeCounts(1, 0, 0),
            Uuid.CreateVersion4()).IsSuccess);
        Assert.True(owner.ApplyVersion(Uuid.CreateVersion4(), 2, Uuid.CreateVersion4(), publication, 2,
            entries, ["new-control"], ["changed-policy"]).IsSuccess);
        await source.Writer.SaveAsync(owner, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        MethodologyTemplateAppliedV4? applied = null;
        await foreach (var item in source.Events.ReadAsync(owner.Stream, 0))
            applied = item.Event as MethodologyTemplateAppliedV4 ?? applied;
        Assert.NotNull(applied);
        var retry = new RequestError(RequestErrorKind.Conflict, "Destination source is not visible yet.", isTransient: true);
        var scenario = new ReactorScenario(new TenantId(tenant.ToString()));
        TypedReactionBus.FailWith<ApplyMethodologyTemplateEntry>(scenario, retry);
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new MethodologyTemplateEntryApplicationReactor(TypedReactionBus.For(scenario));
        var identity = new CheckpointIdentity(MethodologyTemplateEntryApplicationReactor.WorkloadName,
            EventStreamPattern.ForTenant()).BindTenant(new TenantId(tenant.ToString()));

        // Act
        await Assert.ThrowsAsync<ProcessorFailureException>(() => CheckpointedReactor.RunAsync(reactor, checkpoints,
            MethodologyTemplateEntryApplicationReactor.WorkloadName, owner.Stream, applied, TestContext.Current.CancellationToken));
        var held = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);
        TypedReactionBus.Succeed<ApplyMethodologyTemplateEntry>(scenario);
        await CheckpointedReactor.RunAsync(reactor, checkpoints, MethodologyTemplateEntryApplicationReactor.WorkloadName, owner.Stream, applied,
            TestContext.Current.CancellationToken);
        var sent = TypedReactionBus.Sent(scenario).OfType<ApplyMethodologyTemplateEntry>().ToArray();

        // Assert
        Assert.Equal(ProjectionCheckpoint.Start, held);
        Assert.NotEqual(ProjectionCheckpoint.Start, await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken));
        Assert.Equal(3, sent.Length);
        Assert.Equal(sent[0], sent[1]);
        Assert.Equal("new-control", sent[1].EntryKey);
        Assert.Equal("changed-policy", sent[2].EntryKey);
        Assert.All(sent, command =>
        {
            Assert.Equal(tenant, command.TenantId);
            Assert.Equal(program, command.ProgramId);
            Assert.Equal(template, command.TemplateId);
            Assert.Equal(applied.Metadata.EventId, command.Source.EventId);
            Assert.Equal(Uuid.CreateVersion5(applied.Metadata.EventId, "apply-template-entry:" + command.EntryKey), command.CommandId);
        });
    }

    [Fact]
    public async Task ShouldRefuseBeforeResolvingOrDispatchingGivenPersonalEntryReactionCaller()
    {
        // Arrange
        var request = new ApplyMethodologyTemplateEntry(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            1, "entry", new NativeFactReference(new EventStreamAddress("realm", "area", "resource"), Uuid.CreateVersion4(), 1),
            0, Uuid.CreateVersion4());
        var handler = new ApplyMethodologyTemplateEntryHandler(null!, null!, null!, null!, null!, null!, null!);

        // Act
        var result = await handler.HandleAsync(MethodologyTemplateScenario.Context(request, Uuid.CreateVersion4()), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, result.Error.Kind);
    }
}

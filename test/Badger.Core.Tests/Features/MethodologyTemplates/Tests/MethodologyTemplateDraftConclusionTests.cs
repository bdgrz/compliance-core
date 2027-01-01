using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Reactors;
using Badger.Features.Proofs.Models;
using Badger.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class MethodologyTemplateDraftConclusionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldHoldCheckpointAndRepeatSameCommandGivenPublicationOrClosureRefusedThenReplayed(bool discard)
    {
        // Arrange
        var template = Uuid.CreateVersion4();
        var draft = Uuid.CreateVersion4();
        DomainEvent fact = discard
            ? new MethodologyTemplateDraftDiscarded(template, draft, 1, Uuid.CreateVersion4(), "Superseded")
            : new MethodologyTemplateDraftApproved(template, draft, 1,
                new ImmutableContentRef(Uuid.CreateVersion4(), new string('a', 64), 2, "application/json",
                    MethodologyTemplateDraft.EntriesSchema), Uuid.CreateVersion4());
        fact.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), MethodologyTemplateDraft.Identity(template, draft),
            4, DateTimeOffset.UnixEpoch));
        var failure = new RequestError(RequestErrorKind.Conflict, "Line operation is pending.", true);
        var scenario = new ReactorScenario();
        TypedReactionBus.FailWith<PublishMethodologyTemplateVersion>(scenario, failure);
        TypedReactionBus.FailWith<CloseMethodologyTemplateDraft>(scenario, failure);
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var pattern = EventStreamPattern.ForPattern(MethodologyTemplate.Realm, MethodologyTemplateDraft.Area);
        var identity = new CheckpointIdentity(MethodologyTemplateDraftConclusionReactor.WorkloadName, pattern);
        await using var fixture = new ApplicationFixture(builder =>
        {
            builder.Services.AddSingleton<IProjectionCheckpointStore>(checkpoints);
            builder.Services.AddSingleton<IRequestBus>(TypedReactionBus.For(scenario));
            builder.AddReactor<MethodologyTemplateDraftConclusionReactor>(
                MethodologyTemplateDraftConclusionReactor.WorkloadName, pattern);
        });
        var events = fixture.Services.GetRequiredService<IEventStore>();
        await events.AppendAsync(new MethodologyTemplateDraft(template, draft).Stream, 0, [fact], TestContext.Current.CancellationToken);

        // Act
        var rejected = await Assert.ThrowsAsync<ProcessorFailureException>(() =>
            fixture.RunProcessorUntilIdleAsync<MethodologyTemplateDraftConclusionReactor>(
                ct: TestContext.Current.CancellationToken).AsTask());
        var held = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);
        TypedReactionBus.Succeed<PublishMethodologyTemplateVersion>(scenario);
        TypedReactionBus.Succeed<CloseMethodologyTemplateDraft>(scenario);
        await fixture.RunProcessorUntilIdleAsync<MethodologyTemplateDraftConclusionReactor>(
            ct: TestContext.Current.CancellationToken);
        var completed = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.Same(failure, rejected.Error);
        Assert.Equal(ProjectionCheckpoint.Start, held);
        Assert.NotEqual(ProjectionCheckpoint.Start, completed);
        if (discard)
        {
            var sent = TypedReactionBus.Sent(scenario).OfType<CloseMethodologyTemplateDraft>().ToArray();
            Assert.Equal(2, sent.Length);
            Assert.Equal(sent[0], sent[1]);
            Assert.Equal(Uuid.CreateVersion5(fact.Metadata.EventId, nameof(CloseMethodologyTemplateDraft)), sent[0].CommandId);
            Assert.Equal(template, sent[0].TemplateId);
            Assert.Equal(draft, sent[0].DraftId);
            Assert.Empty(TypedReactionBus.Sent(scenario).OfType<PublishMethodologyTemplateVersion>());
        }
        else
        {
            var sent = TypedReactionBus.Sent(scenario).OfType<PublishMethodologyTemplateVersion>().ToArray();
            Assert.Equal(2, sent.Length);
            Assert.Equal(sent[0], sent[1]);
            Assert.Equal(Uuid.CreateVersion5(fact.Metadata.EventId, nameof(PublishMethodologyTemplateVersion)), sent[0].CommandId);
            Assert.Equal(template, sent[0].TemplateId);
            Assert.Equal(draft, sent[0].DraftId);
            Assert.Empty(TypedReactionBus.Sent(scenario).OfType<CloseMethodologyTemplateDraft>());
        }
    }
}

using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Reactors;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Proofs.Models;
using Badger.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class MethodologyTemplateNameAdmissionReactorTests
{
    [Fact]
    public async Task ShouldHoldCheckpointAndRepeatSameCreationCommandGivenAdmissionEffectFailsThenReplays()
    {
        // Arrange
        var claimed = Claim();
        var failure = new RequestError(RequestErrorKind.Conflict, "The exact creation source is pending.", true);
        var scenario = new ReactorScenario();
        TypedReactionBus.FailWith<CreateMethodologyTemplateLine>(scenario, failure);
        var pattern = EventStreamPattern.ForPattern(MethodologyTemplate.Realm, MethodologyTemplateNameClaim.Area);
        await using var fixture = new ApplicationFixture(builder =>
        {
            builder.Services.AddSingleton<IRequestBus>(TypedReactionBus.For(scenario));
            builder.AddReactor<MethodologyTemplateNameAdmissionReactor>(
                MethodologyTemplateNameAdmissionReactor.WorkloadName, pattern);
        });
        var identity = new CheckpointIdentity(MethodologyTemplateNameAdmissionReactor.WorkloadName, pattern);
        var events = fixture.Services.GetRequiredService<IEventStore>();
        await events.AppendAsync(claimed.Operation.Owner, 0, [claimed], TestContext.Current.CancellationToken);
        var checkpoints = fixture.Services.GetRequiredService<IProjectionCheckpointStore>();

        // Act
        var rejected = await Assert.ThrowsAsync<ProcessorFailureException>(() =>
            fixture.RunProcessorUntilIdleAsync<MethodologyTemplateNameAdmissionReactor>(
                ct: TestContext.Current.CancellationToken).AsTask());
        var held = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);
        TypedReactionBus.Succeed<CreateMethodologyTemplateLine>(scenario);
        await fixture.RunProcessorUntilIdleAsync<MethodologyTemplateNameAdmissionReactor>(
            ct: TestContext.Current.CancellationToken);
        var done = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);
        var commands = TypedReactionBus.Sent(scenario).OfType<CreateMethodologyTemplateLine>().ToArray();

        // Assert
        Assert.Same(failure, rejected.Error);
        Assert.Equal(ProjectionCheckpoint.Start, held);
        Assert.NotEqual(ProjectionCheckpoint.Start, done);
        Assert.Equal(2, commands.Length);
        Assert.Equal(commands[0], commands[1]);
        Assert.Equal(claimed.Owner.Resource, commands[0].TemplateId.ToString());
        Assert.Equal(Uuid.CreateVersion5(claimed.Metadata.EventId, nameof(CreateMethodologyTemplateLine)), commands[0].CommandId);
    }

    [Fact]
    public async Task ShouldRefuseWithoutSendingGivenClaimTargetsNonPlatformLine()
    {
        // Arrange
        var original = Claim();
        var foreign = new EventStreamAddress(Uuid.CreateVersion4().ToString(), MethodologyTemplate.Area, Uuid.CreateVersion4().ToString());
        var claimed = original with { Owner = foreign };
        claimed.AttachMetadata(original.Metadata);
        var scenario = new ReactorScenario().Given(claimed);
        var pattern = EventStreamPattern.ForPattern(MethodologyTemplate.Realm, MethodologyTemplateNameClaim.Area);
        await using var fixture = new ApplicationFixture(builder =>
        {
            builder.Services.AddSingleton<IRequestBus>(TypedReactionBus.For(scenario));
            builder.AddReactor<MethodologyTemplateNameAdmissionReactor>(
                MethodologyTemplateNameAdmissionReactor.WorkloadName, pattern);
        });
        var identity = new CheckpointIdentity(MethodologyTemplateNameAdmissionReactor.WorkloadName, pattern);
        await fixture.Services.GetRequiredService<IEventStore>().AppendAsync(claimed.Operation.Owner, 0, [claimed], TestContext.Current.CancellationToken);
        var checkpoints = fixture.Services.GetRequiredService<IProjectionCheckpointStore>();

        // Act
        var rejected = await Assert.ThrowsAsync<ProcessorFailureException>(() =>
            fixture.RunProcessorUntilIdleAsync<MethodologyTemplateNameAdmissionReactor>(
                ct: TestContext.Current.CancellationToken).AsTask());
        var held = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<InvalidOperationException>(rejected.InnerException);
        Assert.Empty(TypedReactionBus.Sent(scenario));
        Assert.Equal(ProjectionCheckpoint.Start, held);
    }

    static MethodologyTemplateNameClaimed Claim()
    {
        var owner = new MethodologyTemplateNameClaim("Firm methodology");
        var target = new MethodologyTemplate(Uuid.CreateVersion4()).Stream;
        var command = Uuid.CreateVersion4();
        var creator = Uuid.CreateVersion4();
        var intent = new ImmutableContentRef(Uuid.CreateVersion4(), new string('a', 64), 2, "application/json", MethodologyTemplateNameClaim.CreationSchema);
        var operation = new OperationProvenance(command, command, null, nameof(CreateMethodologyTemplateV3),
            ActorReference.ForPlatformOperator(creator, creator.ToString()), owner.Stream, target.Resource, null,
            intent.Sha256, DateTimeOffset.UnixEpoch, target, target);
        var claimed = new MethodologyTemplateNameClaimed(target, 0, 1, intent, operation,
            new ImmutableContentRef(Uuid.CreateVersion4(), new string('b', 64), 2, "application/json", FirstResponses.Schema));
        claimed.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), owner.Id, 1, DateTimeOffset.UnixEpoch));
        return claimed;
    }
}

using Bdgrz.Compliance.Features.MethodologyTemplates.Aggregates;
using Bdgrz.Compliance.Features.Content.Services;
using Bdgrz.Compliance.Features.MethodologyTemplates.Commands;
using Bdgrz.Compliance.Features.MethodologyTemplates.Events;
using Bdgrz.Compliance.Features.MethodologyTemplates.Handlers;
using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Proofs.Models;
using Bdgrz.Compliance.Features.SourceFacts.Services;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;

public sealed class TemplateApplicationCompletionHistoryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldAdvanceParentOnlyGivenCompleteExactChildHistory(bool hasOutcome)
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero));
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        var command = Uuid.CreateVersion4();
        var parent = new TemplateApplication(tenant, program, template, true);
        var publication = new NativeFactReference(new MethodologyTemplate(template).Stream, Uuid.CreateVersion4(), 1);
        var manifest = new ImmutableContentRef(Uuid.CreateVersion4(), new string('a', 64), 20,
            "application/json", MethodologyTemplateDraft.EntriesSchema);
        var openedParent = await scenario.Executor.ExecuteAsync(parent,
            owner => AggregateOutcome.CommitOnSuccess(owner.ApplyVersion(command, 1, Uuid.CreateVersion4(),
                publication, 0, manifest, ["control"], [])), new RequestDispatchContext(RequestActor.System),
            CancellationToken.None);
        Assert.True(openedParent.IsSuccess);
        var parentFacts = new List<DomainEvent>();
        await foreach (var record in scenario.Events.ReadAsync(parent.Stream, 0, CancellationToken.None))
            parentFacts.Add(record.Event);
        var applicationEvent = Assert.IsType<MethodologyTemplateAppliedV4>(Assert.Single(parentFacts)).Metadata.EventId;

        var child = new TemplateVersionApplication(tenant, program, template, 1);
        var opened = DomainEventSeed.Attach(new TemplateVersionApplicationOpened(tenant, program, template, 1,
            applicationEvent, ["control"], command), child.Id, 1);
        var completed = DomainEventSeed.Attach(new TemplateVersionApplicationCompleted(tenant, program, template, 1,
            applicationEvent, new TemplateApplicationOutcomeCounts(1, 0, 0), command), child.Id, hasOutcome ? 3UL : 2UL);
        DomainEvent[] facts = hasOutcome
            ? [opened, DomainEventSeed.Attach(new TemplateEntryOutcomeRecorded(tenant, program, template, 1,
                applicationEvent, new TemplateEntryOutcome("control", "created", Uuid.CreateVersion4(), null)), child.Id, 2), completed]
            : [opened, completed];
        await scenario.Events.AppendAsync(child.Stream, 0, facts);
        var request = new RecordTemplateApplicationCompleted(tenant, program, template, 1,
            NativeFactReference.Of(child.Stream, completed), hasOutcome ? 2UL : 1UL,
            Uuid.CreateVersion5(completed.Metadata.EventId, nameof(RecordTemplateApplicationCompleted)));
        var handler = new RecordTemplateApplicationCompletedHandler(scenario.Executor,
            new EventStoreSourceFactResolver(scenario.Events), scenario.Content);
        Result? result = null;

        // Act
        var failure = await Record.ExceptionAsync(async () => result = await handler.HandleAsync(
            new RequestContext<RecordTemplateApplicationCompleted>(request, RequestActor.System), CancellationToken.None));
        var after = await scenario.Reader.HydrateAsync(new TemplateApplication(tenant, program, template, true));

        // Assert
        if (hasOutcome)
        {
            Assert.Null(failure);
            Assert.True(result?.IsSuccess, result?.Error?.Message);
            Assert.True(after.IsVersionCompleted);
            Assert.Equal(2UL, after.Version);
        }
        else
        {
            Assert.IsType<ImmutableContentIntegrityException>(failure);
            Assert.Null(result);
            Assert.False(after.IsVersionCompleted);
            Assert.Equal(1UL, after.Version);
        }
    }
}

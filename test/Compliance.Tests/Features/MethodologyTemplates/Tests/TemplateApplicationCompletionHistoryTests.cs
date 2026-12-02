using Bdgrz.Compliance.Features.MethodologyTemplates.Aggregates;
using Bdgrz.Compliance.Features.Content.Services;
using Bdgrz.Compliance.Features.MethodologyTemplates.Commands;
using Bdgrz.Compliance.Features.MethodologyTemplates.Events;
using Bdgrz.Compliance.Features.MethodologyTemplates.Handlers;
using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Bdgrz.Compliance.Features.MethodologyTemplates.Readers;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Proofs.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Services;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;

public sealed class TemplateApplicationCompletionHistoryTests
{
    // The valid case here covers a refusal; the accepted-destination test covers a real risk creation.
    // A successful proposal still needs a real persisted destination acceptance and approved base.
    [Theory]
    [InlineData("valid", false)]
    [InlineData("valid", true)]
    [InlineData("missing", false)]
    [InlineData("missing", true)]
    [InlineData("missing_destination", false)]
    [InlineData("missing_destination", true)]
    [InlineData("nonexistent_destination", false)]
    [InlineData("nonexistent_destination", true)]
    [InlineData("foreign_plan", false)]
    [InlineData("foreign_plan", true)]
    [InlineData("wrong_kind", false)]
    [InlineData("wrong_kind", true)]
    [InlineData("wrong_offset", false)]
    public async Task ShouldAdvanceParentOnlyGivenCompleteExactChildHistory(string history, bool decorated)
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
        var hasOutcome = history != "missing";
        var entryKey = history == "foreign_plan" ? "other" : "control";
        var outcomeKind = history switch
        {
            "wrong_kind" => "proposed",
            "missing_destination" or "nonexistent_destination" => "created",
            _ => "refused",
        };
        var destinationId = Uuid.CreateVersion4();
        var destination = history == "nonexistent_destination"
            ? new NativeFactReference(new EventStreamAddress(tenant.ToString(), "controls", destinationId.ToString()),
                Uuid.CreateVersion4(), 1)
            : null;
        var outcome = outcomeKind == "refused"
            ? new TemplateEntryOutcome(entryKey, "refused", null, "destination_conflict")
            : new TemplateEntryOutcome(entryKey, outcomeKind, destinationId, null, destination);
        var opened = DomainEventSeed.Attach(new TemplateVersionApplicationOpened(tenant, program, template, 1,
            applicationEvent, [entryKey], command), child.Id, 1);
        var completed = DomainEventSeed.Attach(new TemplateVersionApplicationCompleted(tenant, program, template, 1,
            applicationEvent, outcomeKind == "proposed" ? new TemplateApplicationOutcomeCounts(0, 1, 0) :
                outcomeKind == "created" ? new TemplateApplicationOutcomeCounts(1, 0, 0) :
                new TemplateApplicationOutcomeCounts(0, 0, 1), command), child.Id, hasOutcome ? 3UL : 2UL);
        DomainEvent[] facts = hasOutcome
            ? [opened, DomainEventSeed.Attach(new TemplateEntryOutcomeRecorded(tenant, program, template, 1,
                applicationEvent, outcome), child.Id, 2), completed]
            : [opened, completed];
        await scenario.Events.AppendAsync(child.Stream, 0, facts);
        var request = new RecordTemplateApplicationCompleted(tenant, program, template, 1,
            NativeFactReference.Of(child.Stream, completed), history == "wrong_offset" ? 0UL :
                hasOutcome ? 2UL : 1UL,
            Uuid.CreateVersion5(completed.Metadata.EventId, nameof(RecordTemplateApplicationCompleted)));
        var reader = decorated
            ? (IAggregateReader)new TemplateVersionApplicationAggregateReader(scenario.Reader, scenario.Events)
            : scenario.Reader;
        var handler = new RecordTemplateApplicationCompletedHandler(scenario.Executor,
            new EventStoreSourceFactResolver(scenario.Events), scenario.Content, reader, scenario.Events);
        Result? result = null;

        // Act
        var failure = await Record.ExceptionAsync(async () => result = await handler.HandleAsync(
            new RequestContext<RecordTemplateApplicationCompleted>(request, RequestActor.System), CancellationToken.None));
        var after = await scenario.Reader.HydrateAsync(new TemplateApplication(tenant, program, template, true));

        // Assert
        if (history == "valid")
        {
            Assert.Null(failure);
            Assert.True(result?.IsSuccess, result?.Error?.Message);
            Assert.True(after.IsVersionCompleted);
            Assert.Equal(2UL, after.Version);
        }
        else
        {
            if (history == "wrong_offset")
                Assert.IsAssignableFrom<SourceFactVerificationException>(failure);
            else if (history == "nonexistent_destination")
                Assert.IsType<SourceFactUnavailableException>(failure);
            else
                Assert.IsType<ImmutableContentIntegrityException>(failure);
            Assert.Null(result);
            Assert.False(after.IsVersionCompleted);
            Assert.Equal(1UL, after.Version);
        }
    }
}

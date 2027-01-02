using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Queries;
using Badger.Features.Remediation.Reactors;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class OccurrenceFindingTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid ControlId = Uuid.CreateVersion4();
    static readonly ControlBusinessWindow Window = new ControlCalendarWindow(new DateOnly(2026, 10, 1),
        new DateOnly(2026, 11, 1));
    static readonly Uuid OccurrenceId = ControlOccurrenceIdentity.Of(TenantId, ProgramId, ControlId, Window);
    static readonly IImmutableContentStore Content = new FitzKvImmutableContentStore(
        new PersistenceKvClient(new InMemoryKvClient()));

    [Fact]
    public async Task ShouldLeaveFindingDecisionToReviewerGivenFailedAttestation()
    {
        // Arrange
        var attestation = Attestation("failed", "Export tool was down.");
        var attested = await AttestedAsync(attestation, 2);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString()));

        // Act
        await scenario.RunAsync(new ControlOccurrenceFindingReactor(
            TypedReactionBus.For(scenario), Content, await SourcesAsync(scenario, attested)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(TypedReactionBus.Sent(scenario));
    }

    [Fact]
    public async Task ShouldKeepNoFindingGivenReplayedSkippedAttestation()
    {
        // Arrange
        var attestation = Attestation("skipped", "Not performed this month.");
        var attested = await AttestedAsync(attestation, 2);
        var first = new ReactorScenario(new TenantId(TenantId.ToString()));
        var replay = new ReactorScenario(new TenantId(TenantId.ToString()));

        // Act
        await first.RunAsync(new ControlOccurrenceFindingReactor(TypedReactionBus.For(first), Content, await SourcesAsync(first, attested)), TestContext.Current.CancellationToken);
        await replay.RunAsync(new ControlOccurrenceFindingReactor(TypedReactionBus.For(replay), Content, await SourcesAsync(replay, attested)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(TypedReactionBus.Sent(first));
        Assert.Empty(TypedReactionBus.Sent(replay));
    }

    [Fact]
    public async Task ShouldIgnoreCompleteAndNotApplicableResultsGivenAttestation()
    {
        // Arrange
        var complete = await AttestedAsync(Attestation("complete", null), 2);
        var notApplicable = await AttestedAsync(Attestation("not_applicable", "No changes shipped."), 3);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString()));

        // Act
        await scenario.RunAsync(new ControlOccurrenceFindingReactor(
            TypedReactionBus.For(scenario), Content, await SourcesAsync(scenario, complete, notApplicable)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(TypedReactionBus.Sent(scenario));
    }

    [Fact]
    public async Task ShouldRaiseOneFindingPerRequestedActionGivenActionRequestedReview()
    {
        // Arrange
        var decisionId = Uuid.CreateVersion4();
        var review = await ControlOperatingContent.WriteAsync(Content, TenantId,
            ControlOperatingContent.ReviewSchema, new ControlOccurrenceReviewView(decisionId,
                Uuid.CreateVersion4(), 1, "action_requested", "Two follow-ups.",
                ["Automate removal.", "Train managers."], Uuid.CreateVersion4(),
                ActorReference.ForMember(Uuid.CreateVersion4(), "Reviewer"), DateTimeOffset.UtcNow, null, "raise", "Explicit follow-ups."),
            CancellationToken.None);
        var reviewed = DomainEventSeed.Attach(new ControlOccurrenceReviewed(TenantId, ProgramId, ControlId,
            OccurrenceId, 3, review, Provenance(), review, null), OccurrenceId, 3);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString()));

        // Act
        await scenario.RunAsync(new ControlOccurrenceFindingReactor(
            TypedReactionBus.For(scenario), Content, await SourcesAsync(scenario, reviewed)), TestContext.Current.CancellationToken);

        // Assert
        var requests = TypedReactionBus.Sent(scenario).Cast<RaiseOccurrenceFinding>().ToArray();
        Assert.Equal(["Automate removal.", "Train managers."], requests.Select(r => r.SourceText));
        Assert.All(requests, request => Assert.Equal("occurrence_review", request.SourceKind));
        Assert.Equal(2, requests.Select(request => request.FindingId).Distinct().Count());
    }

    [Theory]
    [InlineData("raise", true)]
    [InlineData("none", false)]
    public async Task ShouldUseCommittedReviewerDecisionGivenNoRequestedActions(string decision, bool raises)
    {
        // Arrange
        var decisionId = Uuid.CreateVersion4();
        var reference = await ControlOperatingContent.WriteAsync(Content, TenantId,
            ControlOperatingContent.ReviewSchema, new ControlOccurrenceReviewView(decisionId,
                Uuid.CreateVersion4(), 1, "accepted", "Reviewed the failure.", [], Uuid.CreateVersion4(),
                ActorReference.ForMember(Uuid.CreateVersion4(), "Reviewer"), DateTimeOffset.UtcNow, null,
                decision, "The recurring failure requires investigation."), CancellationToken.None);
        var reviewed = DomainEventSeed.Attach(new ControlOccurrenceReviewed(TenantId, ProgramId, ControlId,
            OccurrenceId, 3, reference, Provenance(), reference, null), OccurrenceId, 3);
        var first = new ReactorScenario(new TenantId(TenantId.ToString()));
        var replay = new ReactorScenario(new TenantId(TenantId.ToString()));

        // Act
        await first.RunAsync(new ControlOccurrenceFindingReactor(TypedReactionBus.For(first), Content, await SourcesAsync(first, reviewed)), TestContext.Current.CancellationToken);
        await replay.RunAsync(new ControlOccurrenceFindingReactor(TypedReactionBus.For(replay), Content, await SourcesAsync(replay, reviewed)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(raises ? 1 : 0, TypedReactionBus.Sent(first).Count);
        Assert.Equal(TypedReactionBus.Sent(first), TypedReactionBus.Sent(replay));
        if (raises)
        {
            var request = Assert.IsType<RaiseOccurrenceFinding>(Assert.Single(TypedReactionBus.Sent(first)));
            Assert.Equal(Uuid.CreateVersion5(decisionId, "finding"), request.FindingId);
            Assert.Equal("occurrence_review", request.SourceKind);
            Assert.Equal(decisionId.ToString(), request.SourceVersion);
            Assert.Equal("The recurring failure requires investigation.", request.SourceText);
        }
    }

    [Fact]
    public async Task ShouldConvertExceptionIdempotentlyGivenSystemReaction()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        var failed = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed, "failed",
            [], "Export tool was down."));
        var attestationId = failed.Attestations[0].AttestationId;
        var reaction = new RaiseOccurrenceFinding(fixture.TenantId, fixture.ProgramId,
            Uuid.CreateVersion5(attestationId, "finding"), fixture.ControlId,
            failed.OccurrenceId, attestationId.ToString(), "control_occurrence",
            "failed: Export tool was down.");
        await RequestScenario.For(fixture.Provider).GivenActor(RequestActor.System)
            .When(reaction, TestContext.Current.CancellationToken).ExpectSuccess();

        // Act
        await RequestScenario.For(fixture.Provider).GivenActor(RequestActor.System)
            .When(reaction, TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        var finding = await fixture.GetFindingAsync(reaction.FindingId);
        Assert.Equal("control_occurrence", finding.Source.Kind);
        Assert.Equal(failed.OccurrenceId, finding.Source.RecordId);
        Assert.Equal("failed: Export tool was down.", finding.Source.SourceText);
        Assert.Equal(fixture.OwnerMemberId, finding.OwnerMemberId);
        Assert.Equal("system_process", finding.RaisedBy.Kind);
        var findings = await fixture.AsAsync(fixture.OutsiderUserId, new ListFindings(
            fixture.TenantId, fixture.ProgramId));
        Assert.Single(findings.Items);
        await fixture.Scenario(fixture.LeadUserId).When(reaction, TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldCreateCorrectiveActionGivenManagementRequestedAction()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));
        var reviewed = await fixture.AsAsync(fixture.ReviewerUserId,
            fixture.Review(submitted, "action_requested", ["Automate leaver removal."]));
        var decisionId = reviewed.Reviews[0].DecisionId;
        var findingId = Uuid.CreateVersion5(decisionId, "requested-action-0");

        // Act
        await RequestScenario.For(fixture.Provider).GivenActor(RequestActor.System)
            .When(new RaiseOccurrenceFinding(fixture.TenantId, fixture.ProgramId, findingId,
                fixture.ControlId, reviewed.OccurrenceId, decisionId.ToString(),
                "occurrence_review", "Automate leaver removal."), TestContext.Current.CancellationToken)
            .ExpectSuccess();

        // Assert
        var finding = await fixture.GetFindingAsync(findingId);
        Assert.Equal(decisionId.ToString(), finding.Source.Version);
        var action = Assert.Single(finding.CorrectiveActions);
        Assert.Equal("Automate leaver removal.", action.Description);
        Assert.Equal(fixture.OwnerMemberId, action.OwnerMemberId);
        var work = await fixture.AsAsync(fixture.OwnerUserId, new ListMyControlWork(
            fixture.TenantId, fixture.ProgramId));
        Assert.Contains(work.Items, item => item.Kind == "corrective_action" &&
            item.FindingId == findingId);
    }

    [Fact]
    public async Task ShouldAdmitDefaultActionAtomicallyAndMaterializeItGivenManagementRequestedAction()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));
        var reviewed = await fixture.AsAsync(fixture.ReviewerUserId,
            fixture.Review(submitted, "action_requested", ["Automate leaver removal."]));
        var decisionId = reviewed.Reviews[0].DecisionId;
        var findingId = Uuid.CreateVersion5(decisionId, "requested-action-0");
        await RequestScenario.For(fixture.Provider).GivenActor(RequestActor.System)
            .When(new RaiseOccurrenceFinding(fixture.TenantId, fixture.ProgramId, findingId, fixture.ControlId,
                reviewed.OccurrenceId, decisionId.ToString(), "occurrence_review", "Automate leaver removal."), TestContext.Current.CancellationToken)
            .ExpectSuccess();

        // Act
        var stream = await fixture.FindingStreamAsync(findingId);
        var source = await fixture.FindingHistoryAsync(findingId);
        var before = await fixture.GetFindingAsync(findingId);
        await fixture.MaterializeAsync(findingId);
        var after = await fixture.GetFindingAsync(findingId);

        // Assert
        Assert.Equal(2, stream.Revision);
        Assert.Equal(["FindingRaisedV2", "CorrectiveActionAdmitted"], source.Facts.Select(fact => fact.GetType().Name));
        Assert.Equal(FindingRules.RoutedActionId(findingId), Assert.Single(source.Admitted).Operation.LogicalId);
        Assert.Equal(0, Assert.Single(before.CorrectiveActions).Revision);
        Assert.Equal(1, Assert.Single(after.CorrectiveActions).Revision);
        Assert.Equal("system_process", Assert.Single(after.CorrectiveActions).AddedBy.Kind);
    }

    static async Task<ControlOccurrenceAttested> AttestedAsync(ControlAttestationView attestation, long revision)
    {
        var content = await ControlOperatingContent.WriteAsync(Content, TenantId,
            ControlOperatingContent.AttestationSchema, attestation, CancellationToken.None);
        return DomainEventSeed.Attach(new ControlOccurrenceAttested(TenantId, ProgramId, ControlId, OccurrenceId,
            revision, content, Provenance(), content, null), OccurrenceId, (ulong)revision);
    }

    static async Task<ISourceFactResolver> SourcesAsync(ReactorScenario scenario, params DomainEvent[] triggers)
    {
        var owner = new ControlOccurrence(TenantId, ProgramId, ControlId, OccurrenceId);
        var now = DateTimeOffset.UtcNow;
        var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Owner");
        var terms = new ControlOccurrenceTerms("recurring", Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), new DateOnly(2026, 11, 5), null,
            new OperatingHolder("member", Uuid.CreateVersion4()), actor, now, Window);
        Assert.True(owner.Materialize(NativeFacts.Root(owner, Uuid.CreateVersion4(),
            nameof(MaterializeControlOccurrence), null), terms, NativeFacts.Ref()).IsSuccess);
        var prefix = new List<DomainEvent>(new AggregateScenario<ControlOccurrence>(owner).PendingEvents);
        if (triggers[0] is ControlOccurrenceReviewed)
            prefix.Add(await AttestedAsync(Attestation("complete", null), 2));
        prefix.AddRange(triggers);
        var store = new InMemoryEventStore();
        await store.AppendAsync(owner.Stream, 0, prefix.ToArray(), CancellationToken.None);
        scenario.GivenStream(owner.Stream, prefix.ToArray());
        return new EventStoreSourceFactResolver(store);
    }

    static OperationProvenance Provenance()
    {
        var stream = new ControlOccurrence(TenantId, ProgramId, ControlId, OccurrenceId).Stream;
        var commandId = Uuid.CreateVersion4();
        return new OperationProvenance(commandId, commandId, null, "AttestControlOccurrence",
            ActorReference.ForMember(Uuid.CreateVersion4(), "Owner"), stream, "initial", null, new string('a', 64),
            DateTimeOffset.UtcNow, stream, stream);
    }

    static ControlAttestationView Attestation(string result, string? rationale) => new(
        Uuid.CreateVersion4(), 1, result, DateTimeOffset.UtcNow, null, null, null, rationale, [],
        new OperatingHolder("member", Uuid.CreateVersion4()), Uuid.CreateVersion4(),
        ActorReference.ForMember(Uuid.CreateVersion4(), "Owner"), DateTimeOffset.UtcNow,
        Uuid.CreateVersion4(), Uuid.CreateVersion4(), []);
}

using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Persistence;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Queries;
using Badger.Features.Evaluations.Reactors;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Queries;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Evaluations.Tests;

public sealed class EvaluationDeviationFindingTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid ControlId = Uuid.CreateVersion4();
    static readonly Uuid EvaluationId = Uuid.CreateVersion4();

    static EvaluationDeviationView Deviation(string classification) => new(
        Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1, classification, "Leavers kept access.",
        classification == "material" ? "pending_routing" : "dispositioned", null, null, null, null,
        ActorReference.ForMember(Uuid.CreateVersion4(), "Owner"), DateTimeOffset.UtcNow);

    [Fact]
    public async Task ShouldRouteOnlyMaterialDeviationsGivenSubmissionFact()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var material = Deviation("material");
        var submission = new EvaluationSubmissionView(1, [], "ineffective", [],
            [material, Deviation("minor")], ActorReference.ForMember(Uuid.CreateVersion4(), "Owner"),
            DateTimeOffset.UtcNow);
        var reference = await NativeContent.WriteAsync(content, TenantId, ControlEvaluationContent.SubmissionSchema,
            submission, TestContext.Current.CancellationToken);
        var owner = new ControlEvaluation(TenantId, EvaluationId);
        var trigger = Submitted(owner, reference);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString()));
        var sources = await SourcesAsync(scenario, trigger);

        // Act
        await scenario.RunAsync(new ControlEvaluationDeviationFindingReactor(
            TypedReactionBus.For(scenario), content, sources), TestContext.Current.CancellationToken);

        // Assert
        var request = Assert.IsType<RaiseEvaluationDeviationFinding>(
            Assert.Single(TypedReactionBus.Sent(scenario)));
        Assert.Equal(material.DeviationId, request.DeviationId);
        Assert.Equal(Uuid.CreateVersion5(material.DeviationId, "finding"), request.FindingId);
        Assert.Equal(EvaluationId, request.EvaluationId);
    }

    [Fact]
    public async Task ShouldRetryTransientlyGivenSubmissionContentThatCannotBeVerified()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString()));
        var sources = await SourcesAsync(scenario, Submitted(new ControlEvaluation(TenantId, EvaluationId),
            NativeFacts.Ref(ControlEvaluationContent.SubmissionSchema)));

        // Act
        var failure = await Assert.ThrowsAnyAsync<Exception>(() => scenario.RunAsync(
            new ControlEvaluationDeviationFindingReactor(TypedReactionBus.For(scenario),
                content, sources), TestContext.Current.CancellationToken));

        // Assert
        Assert.Empty(TypedReactionBus.Sent(scenario));
        Assert.NotNull(failure);
    }

    [Fact]
    public async Task ShouldRejectForgedSubmissionGivenAnotherCommittedPayloadWithSameEventIdentity()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var material = Deviation("material");
        var submission = new EvaluationSubmissionView(1, [], "ineffective", [], [material],
            ActorReference.ForMember(Uuid.CreateVersion4(), "Owner"), DateTimeOffset.UtcNow);
        var reference = await NativeContent.WriteAsync(content, TenantId, ControlEvaluationContent.SubmissionSchema,
            submission, TestContext.Current.CancellationToken);
        var owner = new ControlEvaluation(TenantId, EvaluationId);
        var actual = Submitted(owner, reference);
        var store = new InMemoryEventStore();
        DomainEventSeed.Attach(actual, owner.Id, 1);
        await store.AppendAsync(owner.Stream, 0, [actual], TestContext.Current.CancellationToken);
        var forged = actual with { ProgramId = Uuid.CreateVersion4() };
        forged.AttachMetadata(actual.Metadata);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString())).GivenStream(owner.Stream, forged);
        var sources = new EventStoreSourceFactResolver(store);

        // Act
        var error = await Record.ExceptionAsync(() => scenario.RunAsync(new ControlEvaluationDeviationFindingReactor(
            TypedReactionBus.For(scenario), content, sources), TestContext.Current.CancellationToken));

        // Assert
        var processorFailure = Assert.IsType<ProcessorFailureException>(error);
        Assert.Null(processorFailure.InnerException);
        Assert.False(processorFailure.Error!.IsTransient);
        Assert.Contains("differs", processorFailure.Error.Message, StringComparison.Ordinal);
        Assert.Empty(TypedReactionBus.Sent(scenario));
    }

    static async Task<ISourceFactResolver> SourcesAsync(ReactorScenario scenario, ControlEvaluationSubmitted source)
    {
        var store = new InMemoryEventStore();
        DomainEventSeed.Attach(source, EvaluationId, 1);
        await store.AppendAsync(source.Operation.Owner, 0, [source]);
        scenario.GivenStream(source.Operation.Owner, source);
        return new EventStoreSourceFactResolver(store);
    }

    static ControlEvaluationSubmitted Submitted(ControlEvaluation owner, Badger.Features.Proofs.Models.ImmutableContentRef reference) =>
        new(TenantId, ProgramId, ControlId, EvaluationId, 5, reference,
            NativeFacts.Root(owner, Uuid.CreateVersion4(), "SubmitControlEvaluation", 4), NativeFacts.Ref(),
            NativeFacts.Ref());

    [Fact]
    public async Task ShouldRaiseOwnedFindingWithCorrectiveActionIdempotentlyGivenSystemReaction()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.GetOrDefineEvaluationPlanAsync(
            [new("implementation", "reperformance", [new("artifact", "exports/q3.csv", "sha256:1")],
                "Every leaver was removed.")]);
        var evaluation = await fixture.AsAsync(fixture.OwnerUserId, new StartControlEvaluation(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, plan.PlanVersionId));
        evaluation = await fixture.AsAsync(fixture.OwnerUserId, new RecordControlEvaluationStep(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, evaluation.EvaluationId,
            evaluation.Steps[0].StepId, evaluation.Revision, "not_met", "Two leavers active.",
            evaluation.Steps[0].InspectedItems, "material", "Two leavers kept access."));
        evaluation = await fixture.AsAsync(fixture.OwnerUserId, new SubmitControlEvaluation(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, evaluation.EvaluationId,
            evaluation.Revision,
            [new("design", "not_tested", "Out of scope."),
                new("implementation", "ineffective", "Leavers kept access."),
                new("evidence_sufficiency", "not_tested", "Out of scope.")]));
        var deviation = Assert.Single(evaluation.Deviations);
        var reaction = new RaiseEvaluationDeviationFinding(fixture.TenantId, fixture.ProgramId,
            Uuid.CreateVersion5(deviation.DeviationId, "finding"), fixture.ControlId,
            evaluation.EvaluationId, deviation.DeviationId);
        await RequestScenario.For(fixture.Provider).GivenActor(RequestActor.System)
            .When(reaction, TestContext.Current.CancellationToken).ExpectSuccess();

        // Act
        await RequestScenario.For(fixture.Provider).GivenActor(RequestActor.System)
            .When(reaction, TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        var finding = await fixture.GetFindingAsync(reaction.FindingId);
        Assert.Equal("evaluation_deviation", finding.Source.Kind);
        Assert.Equal(deviation.DeviationId, finding.Source.RecordId);
        Assert.Equal("Two leavers kept access.", finding.Source.SourceText);
        Assert.Equal(fixture.OwnerMemberId, finding.OwnerMemberId);
        Assert.Single(finding.CorrectiveActions);
        Assert.Contains(new FindingLink("control_evaluation", evaluation.EvaluationId.ToString()),
            finding.Links);
        var findings = await fixture.AsAsync(fixture.OutsiderUserId, new ListFindings(
            fixture.TenantId, fixture.ProgramId));
        Assert.Single(findings.Items);
        var read = await fixture.AsAsync(fixture.OutsiderUserId, new GetControlEvaluation(
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, evaluation.EvaluationId));
        Assert.Equal("routed_to_finding", Assert.Single(read.Deviations).Status);
        await fixture.Scenario(fixture.LeadUserId).When(reaction, TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Forbidden);
    }
}

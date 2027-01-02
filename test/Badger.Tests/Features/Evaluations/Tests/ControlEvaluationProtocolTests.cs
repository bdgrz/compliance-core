using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Queries;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.Evaluations.Tests;

/// <summary>
///     The independent evaluation protocol: every evaluation is its own stream, every command is an identified
///     operation, a retest names the exact accepting review of its predecessor and never writes it, and large
///     inspected selections are immutable content.
/// </summary>
public sealed class ControlEvaluationProtocolTests
{
    static readonly IReadOnlyList<EvaluationAssertionConclusion> Ineffective =
    [
        new("design", "effective", "Design meets the objective."),
        new("implementation", "ineffective", "Leavers kept access."),
        new("evidence_sufficiency", "effective", "Evidence is sufficient."),
    ];

    static StartControlEvaluation StartRequest(OperationsFixture fixture, Badger.Features.Evaluations.Models.ControlEvaluationPlanVersionView plan,
        Uuid? retestOf = null, Uuid? evaluationId = null) => new(evaluationId ?? Uuid.CreateVersion4(), fixture.TenantId,
        fixture.ProgramId, fixture.ControlId, plan.PlanVersionId, retestOf);

    static async Task<ControlEvaluationView> AcceptedWithMaterialDeviationAsync(OperationsFixture fixture)
    {
        var evaluation = await ControlEvaluationTests.RecordAllAsync(fixture, await ControlEvaluationTests.StartAsync(fixture),
            implementation: "not_met", classification: "material");
        var submitted = await fixture.AsAsync(fixture.OwnerUserId,
            ControlEvaluationTests.Submit(fixture, evaluation, Ineffective));
        return await fixture.AsAsync(fixture.ApproverUserId, ControlEvaluationTests.Review(fixture, submitted, "accepted"));
    }

    static async Task<Result<ControlEvaluationView>> StartRawAsync(OperationsFixture fixture, Uuid userId,
        StartControlEvaluation request)
    {
        await using var scope = fixture.Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            new RequestDispatchContext(ProgramManagementServices.Actor(userId), new DirectInvocation()),
            TestContext.Current.CancellationToken);
    }

    static async Task<List<DomainEventRecord>> StreamAsync(OperationsFixture fixture, Uuid evaluationId)
    {
        var records = new List<DomainEventRecord>();
        await foreach (var record in fixture.Provider.GetRequiredService<IEventStore>().ReadAsync(
                           new ControlEvaluation(fixture.TenantId, evaluationId).Stream, 0, CancellationToken.None))
            records.Add(record);
        return records;
    }

    [Fact]
    public async Task ShouldReturnOriginalViewGivenExactStartRetryAfterLaterWork()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();
        var request = StartRequest(fixture, plan);
        var first = await fixture.AsAsync(fixture.OwnerUserId, request);
        var stepped = await fixture.AsAsync(fixture.OwnerUserId, new RecordControlEvaluationStep(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, first.EvaluationId, first.Steps[0].StepId,
            first.Revision, "met", "Inspected the exact items.", first.Steps[0].InspectedItems));

        // Act
        var retried = await fixture.AsAsync(fixture.OwnerUserId, request);

        // Assert
        Assert.Equal(WireJson.Of(first), WireJson.Of(retried));
        Assert.Equal(1, retried.Revision);
        Assert.Equal(2, stepped.Revision);
        Assert.Equal(2, (await StreamAsync(fixture, first.EvaluationId)).Count);
    }

    [Fact]
    public async Task ShouldConflictGivenSameEvaluationIdWithChangedActorOrIntent()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();
        var request = StartRequest(fixture, plan);
        var first = await fixture.AsAsync(fixture.OwnerUserId, request);

        // Act
        // Assert
        await fixture.Scenario(fixture.OwnerUserId).When(request with { RetestOfEvaluationId = first.EvaluationId }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.LeadUserId).When(request, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.OwnerUserId).When(request with { PlanVersionId = Uuid.CreateVersion4() }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        Assert.Single(await StreamAsync(fixture, first.EvaluationId));
    }

    [Fact]
    public async Task ShouldReturnOriginalViewAndConflictOnChangedIntentGivenRetriesOfEveryEvaluationCommand()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var started = await ControlEvaluationTests.StartAsync(fixture);
        var firstStep = new RecordControlEvaluationStep(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            fixture.ControlId, started.EvaluationId, started.Steps[0].StepId, started.Revision, "met",
            "Inspected the exact items.", started.Steps[0].InspectedItems);
        var stepResult = await fixture.AsAsync(fixture.OwnerUserId, firstStep);
        var evaluation = await ControlEvaluationTests.RecordAllAsyncFrom(fixture, stepResult, 1);
        var submit = ControlEvaluationTests.Submit(fixture, evaluation);
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, submit);
        var review = ControlEvaluationTests.Review(fixture, submitted, "changes_requested");
        var reviewed = await fixture.AsAsync(fixture.ApproverUserId, review);

        // Act
        var stepAgain = await fixture.AsAsync(fixture.OwnerUserId, firstStep);
        var submitAgain = await fixture.AsAsync(fixture.OwnerUserId, submit);
        var reviewAgain = await fixture.AsAsync(fixture.ApproverUserId, review);

        // Assert
        Assert.Equal(WireJson.Of(stepResult), WireJson.Of(stepAgain));
        Assert.Equal(WireJson.Of(submitted), WireJson.Of(submitAgain));
        Assert.Equal(WireJson.Of(reviewed), WireJson.Of(reviewAgain));
        Assert.Equal(2, stepAgain.Revision);
        Assert.Equal("submitted", submitAgain.State);
        Assert.Equal("changes_requested", reviewAgain.LatestReview!.Decision);
        await fixture.Scenario(fixture.OwnerUserId).When(firstStep with { Rationale = "A different rationale." }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        await PersonalControlEvaluationTransportTests.HttpAsync(fixture.Provider, fixture.OwnerUserId,
            submit with
            {
                Conclusions = [new("design", "effective", "Changed."), ControlEvaluationTests.AllEffectiveConclusions[1],
                    ControlEvaluationTests.AllEffectiveConclusions[2]],
            },
            RequestErrorKind.Conflict);
        await PersonalControlEvaluationTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId,
            review with { Rationale = "A different rationale." }, RequestErrorKind.Conflict);
        Assert.Equal(6, (await StreamAsync(fixture, started.EvaluationId)).Count);
    }

    [Fact]
    public async Task ShouldAppendNothingGivenUnknownReviewDecision()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var submitted = await ControlEvaluationTests.SubmittedAsync(fixture);
        var before = (await StreamAsync(fixture, submitted.EvaluationId)).Count;

        // Act
        var result = await PersonalControlEvaluationTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId,
            ControlEvaluationTests.Review(fixture, submitted, "approved_maybe"), RequestErrorKind.Validation);
        var after = (await StreamAsync(fixture, submitted.EvaluationId)).Count;

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task ShouldRejectReviewGivenRevisionFromBeforeSubmissionAndSubmitGivenStaleRevision()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var recorded = await ControlEvaluationTests.RecordAllAsync(fixture, await ControlEvaluationTests.StartAsync(fixture));

        // Act
        var early = await PersonalControlEvaluationTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId,
            ControlEvaluationTests.Review(fixture, recorded, "accepted"), RequestErrorKind.Conflict);
        var submitted = await fixture.AsAsync(fixture.OwnerUserId, ControlEvaluationTests.Submit(fixture, recorded));
        var stale = await PersonalControlEvaluationTransportTests.HttpAsync(fixture.Provider, fixture.OwnerUserId,
            ControlEvaluationTests.Submit(fixture, recorded), RequestErrorKind.Conflict);
        var preSubmit = await PersonalControlEvaluationTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId,
            ControlEvaluationTests.Review(fixture, recorded, "accepted"), RequestErrorKind.Conflict);

        // Assert
        Assert.False(early.IsSuccess);
        Assert.False(stale.IsSuccess);
        Assert.False(preSubmit.IsSuccess);
        Assert.Equal("submitted", submitted.State);
        Assert.Equal(recorded.Revision + 1, (await StreamAsync(fixture, recorded.EvaluationId)).Count);
    }

    [Fact]
    public async Task ShouldBindRetestToExactPredecessorReviewAndLeavePredecessorUntouchedGivenRetestStart()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var accepted = await AcceptedWithMaterialDeviationAsync(fixture);
        var predecessorBefore = await StreamAsync(fixture, accepted.EvaluationId);
        var acceptingReview = predecessorBefore.Select(static record => record.Event).OfType<ControlEvaluationReviewed>().Last();
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();

        // Act
        var retest = await fixture.AsAsync(fixture.OwnerUserId,
            StartRequest(fixture, plan, accepted.EvaluationId, ControlEvaluation.RetestIdFor(accepted.EvaluationId, 1)));
        var predecessorAfter = await StreamAsync(fixture, accepted.EvaluationId);
        var read = await fixture.AsAsync(fixture.OutsiderUserId, new GetControlEvaluation(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId, accepted.EvaluationId));
        var retestFacts = await StreamAsync(fixture, retest.EvaluationId);

        // Assert
        Assert.Equal(predecessorBefore.Count, predecessorAfter.Count);
        Assert.Equal(predecessorBefore.Select(static record => record.Event.Metadata.EventId),
            predecessorAfter.Select(static record => record.Event.Metadata.EventId));
        Assert.Equal(accepted.Revision, read.Revision);
        Assert.Equal("in_progress", read.RetestStatus);
        Assert.Equal([retest.EvaluationId], read.RetestEvaluationIds);
        var started = Assert.IsType<ControlEvaluationStarted>(Assert.Single(retestFacts).Event);
        Assert.Equal(accepted.EvaluationId, started.RetestOfEvaluationId);
        Assert.Equal(new NativeFactReference(new ControlEvaluation(fixture.TenantId, accepted.EvaluationId).Stream,
            acceptingReview.Metadata.EventId, acceptingReview.Metadata.AggregateVersion), started.RetestPredecessor);
        Assert.Equal([Assert.Single(accepted.Deviations).DeviationId], retest.RetestOfDeviationIds);
        Assert.Equal(1, retest.Revision);
    }

    [Fact]
    public async Task ShouldStartOneRetestGivenTwoMembersStartConcurrently()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var accepted = await AcceptedWithMaterialDeviationAsync(fixture);
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();
        var read = await fixture.AsAsync(fixture.OutsiderUserId, new GetControlEvaluation(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId, accepted.EvaluationId));
        var request = StartRequest(fixture, plan, accepted.EvaluationId, read.NextRetestEvaluationId);

        // Act
        var results = await Task.WhenAll(StartRawAsync(fixture, fixture.OwnerUserId, request),
            StartRawAsync(fixture, fixture.LeadUserId, request));

        // Assert
        Assert.Single(results, static result => result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, results.Single(static result => !result.IsSuccess).Error!.Kind);
        Assert.Single(await StreamAsync(fixture, request.EvaluationId));
        var after = await fixture.AsAsync(fixture.OutsiderUserId, new GetControlEvaluation(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId, accepted.EvaluationId));
        Assert.Equal([request.EvaluationId], after.RetestEvaluationIds);
        Assert.Null(after.NextRetestEvaluationId);
    }

    [Fact]
    public async Task ShouldAppendNothingGivenRetestUnderAnotherIdOrWhileOneIsOpen()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var accepted = await AcceptedWithMaterialDeviationAsync(fixture);
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();
        var otherId = StartRequest(fixture, plan, accepted.EvaluationId);
        var second = StartRequest(fixture, plan, accepted.EvaluationId,
            ControlEvaluation.RetestIdFor(accepted.EvaluationId, 2));

        // Act
        var chosen = await StartRawAsync(fixture, fixture.OwnerUserId, otherId);
        await ControlEvaluationTests.StartAsync(fixture, retestOf: accepted.EvaluationId);
        var whileOpen = await StartRawAsync(fixture, fixture.OwnerUserId, second);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, chosen.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, whileOpen.Error?.Kind);
        Assert.Empty(await StreamAsync(fixture, otherId.EvaluationId));
        Assert.Empty(await StreamAsync(fixture, second.EvaluationId));
    }

    [Fact]
    public async Task ShouldAllowNextRetestGivenManagerCancelledAbandonedRetest()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var accepted = await AcceptedWithMaterialDeviationAsync(fixture);
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();
        var abandoned = await ControlEvaluationTests.StartAsync(fixture, retestOf: accepted.EvaluationId);
        var cancel = new CancelControlEvaluation(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            fixture.ControlId, abandoned.EvaluationId, abandoned.Revision, "The evaluator left.");

        // Act
        var cancelled = await fixture.AsAsync(fixture.LeadUserId, cancel);
        var retried = await fixture.AsAsync(fixture.LeadUserId, cancel);
        var released = await fixture.AsAsync(fixture.OutsiderUserId, new GetControlEvaluation(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId, accepted.EvaluationId));
        var next = await fixture.AsAsync(fixture.OwnerUserId, StartRequest(fixture, plan, accepted.EvaluationId,
            released.NextRetestEvaluationId));

        // Assert
        Assert.Equal("cancelled", cancelled.State);
        Assert.Equal("The evaluator left.", cancelled.CancellationRationale);
        Assert.Equal(cancelled.Revision, retried.Revision);
        Assert.Equal(2, (await StreamAsync(fixture, abandoned.EvaluationId)).Count);
        Assert.Equal("required", released.RetestStatus);
        Assert.Equal([abandoned.EvaluationId], released.RetestEvaluationIds);
        Assert.Equal(ControlEvaluation.RetestIdFor(accepted.EvaluationId, 2), next.EvaluationId);
    }

    [Fact]
    public async Task ShouldAppendNothingGivenCancellationByOutsiderOrOfAcceptedEvaluation()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var open = await ControlEvaluationTests.StartAsync(fixture);
        var accepted = await AcceptedWithMaterialDeviationAsync(fixture);
        var outsider = new CancelControlEvaluation(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            fixture.ControlId, open.EvaluationId, open.Revision, "Not mine.");
        var final = new CancelControlEvaluation(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            fixture.ControlId, accepted.EvaluationId, accepted.Revision, "Too late.");

        // Act
        await fixture.Scenario(fixture.OutsiderUserId).When(outsider, TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Forbidden);
        await fixture.Scenario(fixture.LeadUserId).When(final, TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Single(await StreamAsync(fixture, open.EvaluationId));
        Assert.Equal(accepted.Revision, (await StreamAsync(fixture, accepted.EvaluationId)).Count);
    }

    [Fact]
    public async Task ShouldAppendNothingGivenMissingUnacceptedOrOtherControlPredecessor()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();
        var open = await ControlEvaluationTests.StartAsync(fixture);
        var missing = StartRequest(fixture, plan, Uuid.CreateVersion4());
        var unaccepted = StartRequest(fixture, plan, open.EvaluationId);
        var otherControl = StartRequest(fixture, plan, open.EvaluationId) with { ControlId = Uuid.CreateVersion4() };

        // Act
        // Assert
        await fixture.Scenario(fixture.OwnerUserId).When(missing, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
        await fixture.Scenario(fixture.OwnerUserId).When(unaccepted, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.LeadUserId).When(otherControl, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
        Assert.Empty(await StreamAsync(fixture, missing.EvaluationId));
        Assert.Empty(await StreamAsync(fixture, unaccepted.EvaluationId));
        Assert.Single(await StreamAsync(fixture, open.EvaluationId));
    }

    [Fact]
    public async Task ShouldFailClosedGivenRetestNamingAnotherFactThanTheAcceptingReview()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var accepted = await AcceptedWithMaterialDeviationAsync(fixture);
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();
        var predecessorStream = new ControlEvaluation(fixture.TenantId, accepted.EvaluationId).Stream;
        var wrongFact = (await StreamAsync(fixture, accepted.EvaluationId))[0].Event;
        var forged = ControlEvaluation.RetestIdFor(accepted.EvaluationId, 1);
        await EvaluationSeeds.StartAsync(fixture.Provider, fixture.TenantId, fixture.ProgramId, fixture.ControlId,
            forged, fixture.ControlVersionId, plan.PlanVersionId, plan.Version, plan.Steps, fixture.OwnerMemberId,
            "Owner", DateTimeOffset.UtcNow, accepted.EvaluationId,
            new NativeFactReference(predecessorStream, wrongFact.Metadata.EventId, wrongFact.Metadata.AggregateVersion),
            [Assert.Single(accepted.Deviations).DeviationId]);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<ControlEvaluationReader>();

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await reader.ReadViewAsync(fixture.TenantId, fixture.ProgramId, fixture.ControlId, accepted.EvaluationId,
                TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("exact accepting review", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldUpdateDifferentEvaluationsConcurrentlyGivenSameControl()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();
        var left = await fixture.AsAsync(fixture.OwnerUserId, StartRequest(fixture, plan));
        var right = await fixture.AsAsync(fixture.OwnerUserId, StartRequest(fixture, plan));

        // Act
        var results = await Task.WhenAll(
            fixture.AsAsync(fixture.OwnerUserId, ControlEvaluationTests.Record(fixture, left, 0)),
            fixture.AsAsync(fixture.OwnerUserId, ControlEvaluationTests.Record(fixture, right, 0)));

        // Assert
        Assert.All(results, static result => Assert.Equal(2, result.Revision));
        Assert.Equal(2, (await StreamAsync(fixture, left.EvaluationId)).Count);
        Assert.Equal(2, (await StreamAsync(fixture, right.EvaluationId)).Count);
        var listed = await fixture.AsAsync(fixture.OutsiderUserId, new ListControlEvaluations(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId));
        Assert.Equal(2, listed.Items.Length);
    }

    [Fact]
    public async Task ShouldKeepEveryInspectedItemGivenFiftyMaximalItemsInOneStepResult()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var evaluation = await ControlEvaluationTests.StartAsync(fixture);
        var items = Enumerable.Range(0, 50).Select(index => new EvaluationInspectedItem("artifact",
            index.ToString("D4", System.Globalization.CultureInfo.InvariantCulture) + new string('r', 1990),
            new string('v', 200))).ToArray();

        // Act
        var recorded = await fixture.AsAsync(fixture.OwnerUserId, new RecordControlEvaluationStep(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, evaluation.EvaluationId, evaluation.Steps[0].StepId,
            evaluation.Revision, "met", "Inspected every listed item.", items));
        var stream = await StreamAsync(fixture, evaluation.EvaluationId);
        var read = await fixture.AsAsync(fixture.OutsiderUserId, new GetControlEvaluation(fixture.TenantId,
            fixture.ProgramId, fixture.ControlId, evaluation.EvaluationId));

        // Assert
        Assert.Equal(50, recorded.Steps[0].Result!.InspectedItems.Count);
        Assert.Equal(items, read.Steps[0].Result!.InspectedItems);
        var fact = Assert.IsType<ControlEvaluationStepRecorded>(stream[^1].Event);
        Assert.True(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(fact, fact.GetType(),
            ComplianceCoreJsonMetadata.Default).Length < 6 * 1024);
    }
}

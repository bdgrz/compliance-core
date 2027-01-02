using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evaluations.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Work.Tests;

public sealed class FitzControlEvaluationWorkItemDirectoryTests
{
    readonly IImmutableContentStore _content = new FitzKvImmutableContentStore(
        new PersistenceKvClient(new InMemoryKvClient()));

    [Fact]
    public async Task ShouldRejectSkippedEvaluationRevisionGivenProjectedHistory()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var controlId = Uuid.CreateVersion4();
        var evaluationId = Uuid.CreateVersion4();
        var evaluatorId = Uuid.CreateVersion4();
        var actor = ActorReference.ForMember(evaluatorId, "Evaluator");
        var startedAt = new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);
        var procedures = Procedures();
        var directory = new FitzControlEvaluationWorkItemDirectory(new InMemoryKvClient(), _content);
        var identity = new CheckpointIdentity(FitzControlEvaluationWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "control-evaluations"));
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);
        await directory.ApplyAsync(await StartedAsync(tenantId, programId, controlId, evaluationId,
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), evaluatorId, actor, procedures, startedAt), TestContext.Current.CancellationToken);

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await directory.ApplyAsync(await StepAsync(tenantId, programId, controlId, evaluationId, 3, 0,
                procedures, actor, 1, startedAt.AddMinutes(1)), TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("advance its existing source revision", failure.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldProjectOneReviewPerPendingRoundGivenEvaluationLifecycle()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var controlId = Uuid.CreateVersion4();
        var evaluationId = Uuid.CreateVersion4();
        var controlVersionId = Uuid.CreateVersion4();
        var planVersionId = Uuid.CreateVersion4();
        var evaluatorId = Uuid.CreateVersion4();
        var reviewerId = Uuid.CreateVersion4();
        var actor = ActorReference.ForMember(evaluatorId, "Evaluator");
        var reviewer = ActorReference.ForMember(reviewerId, "Reviewer");
        var startedAt = new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);
        var procedures = Procedures();
        var directory = new FitzControlEvaluationWorkItemDirectory(new InMemoryKvClient(), _content);
        var identity = new CheckpointIdentity(FitzControlEvaluationWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "control-evaluations"));
        var firstCheckpoint = new ProjectionCheckpoint(new EventCursor("evaluation-round-one"));
        var secondCheckpoint = new ProjectionCheckpoint(new EventCursor("evaluation-round-two"));
        var finalCheckpoint = new ProjectionCheckpoint(new EventCursor("evaluation-accepted"));

        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await StartedAsync(tenantId, programId, controlId, evaluationId,
                controlVersionId, planVersionId, evaluatorId, actor, procedures, startedAt), TestContext.Current.CancellationToken);
            await ApplyStepResultsAsync(directory, tenantId, programId, controlId, evaluationId,
                procedures, actor, 2, 1, startedAt.AddMinutes(1));
            await directory.ApplyAsync(await SubmittedAsync(tenantId, programId, controlId, evaluationId,
                procedures, actor, 5, 1, startedAt.AddMinutes(2)), TestContext.Current.CancellationToken);
            await batch.CommitAsync(firstCheckpoint, TestContext.Current.CancellationToken);
        }
        var firstRound = await directory.LoadProgramAsync(tenantId, programId,
            CancellationToken.None);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         firstCheckpoint), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await ReviewedAsync(tenantId, programId, controlId, evaluationId,
                reviewerId, reviewer, 6, 1, "changes_requested", startedAt.AddMinutes(3)), TestContext.Current.CancellationToken);
            await ApplyStepResultsAsync(directory, tenantId, programId, controlId, evaluationId,
                procedures, actor, 7, 2, startedAt.AddMinutes(4));
            await directory.ApplyAsync(await SubmittedAsync(tenantId, programId, controlId, evaluationId,
                procedures, actor, 10, 2, startedAt.AddMinutes(5)), TestContext.Current.CancellationToken);
            await batch.CommitAsync(secondCheckpoint, TestContext.Current.CancellationToken);
        }
        var secondRound = await directory.LoadProgramAsync(tenantId, programId,
            CancellationToken.None);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         secondCheckpoint), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await ReviewedAsync(tenantId, programId, controlId, evaluationId,
                reviewerId, reviewer, 11, 2, ControlEvaluationStates.Accepted,
                startedAt.AddMinutes(6)), TestContext.Current.CancellationToken);
            await batch.CommitAsync(finalCheckpoint, TestContext.Current.CancellationToken);
        }
        var accepted = await directory.LoadProgramAsync(tenantId, programId,
            CancellationToken.None);

        // Assert
        Assert.True(firstRound.IsSuccess);
        var first = Assert.Single(firstRound.Value);
        Assert.Equal(WorkSource.ControlEvaluationReview, first.Kind);
        Assert.Equal(evaluationId, first.SourceId);
        Assert.Equal(controlId, first.ControlId);
        Assert.Equal("Review control evaluation", first.Summary);
        Assert.Equal("Control evaluation round 1 is awaiting independent review.", first.Reason);
        Assert.Equal("review", first.NextAction);
        Assert.Equal($"/v1/controls/{controlId}/evaluations/{evaluationId}/reviews", first.ActionPath);
        Assert.Equal(new OperatingHolder(OperatingAuthority.ProgramManagerHolder, programId),
            first.Responsible);
        Assert.Contains(evaluatorId, first.Excluded);
        Assert.Equal(startedAt.AddMinutes(2), first.CreatedAt);
        Assert.Equal(WorkCandidate.IdFor(Uuid.CreateVersion5(evaluationId,
            "control-evaluation-review\n1"), WorkSource.ControlEvaluationReview), first.WorkItemId);

        Assert.True(secondRound.IsSuccess);
        var second = Assert.Single(secondRound.Value);
        Assert.Equal(WorkSource.ControlEvaluationReview, second.Kind);
        Assert.NotEqual(first.WorkItemId, second.WorkItemId);
        Assert.Contains(evaluatorId, second.Excluded);
        Assert.Empty(accepted.Value);
        Assert.Equal(11, await directory.LoadRevisionAsync(tenantId, TestContext.Current.CancellationToken));
        Assert.Equal(finalCheckpoint, await directory.LoadCheckpointAsync(tenantId, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRemoveReviewWorkGivenCancelledEvaluation(bool submitted)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var controlId = Uuid.CreateVersion4();
        var evaluationId = Uuid.CreateVersion4();
        var evaluatorId = Uuid.CreateVersion4();
        var actor = ActorReference.ForMember(evaluatorId, "Evaluator");
        var startedAt = new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);
        var procedures = Procedures();
        var directory = new FitzControlEvaluationWorkItemDirectory(new InMemoryKvClient(), _content);
        var identity = new CheckpointIdentity(FitzControlEvaluationWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "control-evaluations"));
        var opened = new ProjectionCheckpoint(new EventCursor("evaluation-open"));
        var ended = new ProjectionCheckpoint(new EventCursor("evaluation-cancelled"));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await StartedAsync(tenantId, programId, controlId, evaluationId,
                Uuid.CreateVersion4(), Uuid.CreateVersion4(), evaluatorId, actor, procedures, startedAt), TestContext.Current.CancellationToken);
            await ApplyStepResultsAsync(directory, tenantId, programId, controlId, evaluationId,
                procedures, actor, 2, 1, startedAt.AddMinutes(1));
            if (submitted)
                await directory.ApplyAsync(await SubmittedAsync(tenantId, programId, controlId, evaluationId,
                    procedures, actor, 5, 1, startedAt.AddMinutes(5)), TestContext.Current.CancellationToken);
            await batch.CommitAsync(opened, TestContext.Current.CancellationToken);
        }
        var before = await directory.LoadProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);
        var revision = submitted ? 6 : 5;
        var cancelled = new ControlEvaluationCancelled(tenantId, programId, controlId, evaluationId, revision,
            "The control was replaced.", Root(tenantId, evaluationId, Uuid.CreateVersion4(), revision - 1, evaluatorId,
                startedAt.AddMinutes(6)), NativeFacts.Ref(), NativeFacts.Ref());

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, opened),
                         TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(cancelled, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ended, TestContext.Current.CancellationToken);
        }
        var after = await directory.LoadProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(submitted ? 1 : 0, before.Value!.Count);
        Assert.True(after.IsSuccess);
        Assert.Empty(after.Value);
        Assert.Equal(ended, await directory.LoadCheckpointAsync(tenantId, TestContext.Current.CancellationToken));
    }

    static OperationProvenance Root(Uuid tenantId, Uuid evaluationId, Uuid logicalId, long? expected, Uuid actorId,
        DateTimeOffset at) => NativeFacts.Root(new ControlEvaluation(tenantId, evaluationId), logicalId, "Test",
        expected, actorId, at);

    async Task<ControlEvaluationStarted> StartedAsync(Uuid tenantId, Uuid programId, Uuid controlId,
        Uuid evaluationId, Uuid controlVersionId, Uuid planVersionId, Uuid evaluatorId, ActorReference actor,
        IReadOnlyList<EvaluationProcedureStep> procedures, DateTimeOffset startedAt)
    {
        var steps = await NativeContent.WriteAsync(_content, tenantId, ControlEvaluationContent.StepsSchema, procedures);
        var none = await NativeContent.WriteAsync(_content, tenantId, ControlEvaluationContent.RetestDeviationsSchema,
            (IReadOnlyList<Uuid>)[]);
        return new ControlEvaluationStarted(tenantId, programId, controlId, evaluationId, 1, controlVersionId,
            planVersionId, 1, steps, evaluatorId, actor, startedAt, null, null, none,
            Root(tenantId, evaluationId, evaluationId, null, evaluatorId, startedAt), NativeFacts.Ref(),
            NativeFacts.Ref());
    }

    async Task<ControlEvaluationStepRecorded> StepAsync(Uuid tenantId, Uuid programId, Uuid controlId,
        Uuid evaluationId, long revision, int index, IReadOnlyList<EvaluationProcedureStep> procedures,
        ActorReference actor, int round, DateTimeOffset recordedAt)
    {
        var result = await NativeContent.WriteAsync(_content, tenantId, ControlEvaluationContent.ResultSchema,
            new EvaluationStepResultView(round, ControlEvaluationStates.Met, "Inspected the exact items.",
                procedures[index].InspectedItems, actor, recordedAt));
        return new ControlEvaluationStepRecorded(tenantId, programId, controlId, evaluationId, revision,
            ControlEvaluationRules.StepId(evaluationId, index), result, null,
            Root(tenantId, evaluationId, Uuid.CreateVersion4(), revision - 1,
                Uuid.Parse(actor.Id, System.Globalization.CultureInfo.InvariantCulture), recordedAt),
            NativeFacts.Ref(), NativeFacts.Ref());
    }

    async Task ApplyStepResultsAsync(FitzControlEvaluationWorkItemDirectory directory,
        Uuid tenantId, Uuid programId, Uuid controlId, Uuid evaluationId,
        IReadOnlyList<EvaluationProcedureStep> procedures, ActorReference actor, long firstRevision,
        int round, DateTimeOffset recordedAt)
    {
        for (var index = 0; index < procedures.Count; index++)
            await directory.ApplyAsync(await StepAsync(tenantId, programId, controlId, evaluationId,
                firstRevision + index, index, procedures, actor, round, recordedAt.AddMinutes(index)));
    }

    async Task<ControlEvaluationSubmitted> SubmittedAsync(Uuid tenantId, Uuid programId, Uuid controlId,
        Uuid evaluationId, IReadOnlyList<EvaluationProcedureStep> procedures, ActorReference actor,
        long revision, int round, DateTimeOffset submittedAt)
    {
        var steps = procedures.Select((procedure, index) => new ControlEvaluationStepView(
            ControlEvaluationRules.StepId(evaluationId, index), index, procedure.Assertion,
            procedure.Method, procedure.InspectedItems, procedure.ExpectedCondition,
            new EvaluationStepResultView(round, ControlEvaluationStates.Met,
                "Inspected the exact items.", procedure.InspectedItems, actor,
                submittedAt.AddMinutes(-1)))).ToArray();
        var submission = await NativeContent.WriteAsync(_content, tenantId, ControlEvaluationContent.SubmissionSchema,
            new EvaluationSubmissionView(round,
                [new("design", ControlEvaluationStates.Effective, "Design is effective."),
                    new("implementation", ControlEvaluationStates.Effective, "Implementation is effective."),
                    new("evidence_sufficiency", ControlEvaluationStates.Effective, "Evidence is sufficient.")],
                ControlEvaluationStates.Effective, steps, [], actor, submittedAt));
        return new ControlEvaluationSubmitted(tenantId, programId, controlId, evaluationId, revision, submission,
            Root(tenantId, evaluationId, Uuid.CreateVersion4(), revision - 1,
                Uuid.Parse(actor.Id, System.Globalization.CultureInfo.InvariantCulture), submittedAt),
            NativeFacts.Ref(), NativeFacts.Ref());
    }

    async Task<ControlEvaluationReviewed> ReviewedAsync(Uuid tenantId, Uuid programId, Uuid controlId,
        Uuid evaluationId, Uuid reviewerId, ActorReference reviewer, long revision, int round, string decision,
        DateTimeOffset reviewedAt)
    {
        var decisionId = Uuid.CreateVersion4();
        var review = await NativeContent.WriteAsync(_content, tenantId, ControlEvaluationContent.ReviewSchema,
            new ControlEvaluationReviewView(decisionId, round, decision, "Reviewed the submitted evaluation.",
                reviewerId, reviewer, reviewedAt));
        return new ControlEvaluationReviewed(tenantId, programId, controlId, evaluationId, revision, decision, review,
            Root(tenantId, evaluationId, decisionId, revision - 1, reviewerId, reviewedAt), NativeFacts.Ref(),
            NativeFacts.Ref());
    }

    static IReadOnlyList<EvaluationProcedureStep> Procedures() =>
    [
        new("design", "inspection", [new("record", "policy/access-review", "v1")],
            "The policy requires an access review."),
        new("implementation", "reperformance", [new("artifact", "exports/q3.csv", "sha256:ab12")],
            "The export contains every active account."),
        new("evidence_sufficiency", "inspection", [new("artifact", "exports/q3.csv", "sha256:ab12")],
            "The export is complete and dated."),
    ];
}

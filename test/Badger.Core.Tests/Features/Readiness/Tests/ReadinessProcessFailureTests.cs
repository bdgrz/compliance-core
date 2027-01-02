using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Events;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Readers;
using Badger.Features.Readiness.Services;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Collections;
using System.Reflection;
using System.Text.Json;
using Badger.Features.Readiness.Rules;
using Badger.Features.Readiness.History;
using Badger.Features.Readiness.Projections;
using Badger.Features.NativeOperations.Services;
using Badger.Features.SourceFacts.Services;
using Badger.Tests.Features.NamedRecords.Tests;
namespace Badger.Tests.Features.Readiness.Tests;

/// <summary>A run or decision that can never finish ends with a fact, so the program is never held forever.</summary>
public sealed class ReadinessProcessFailureTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("readiness-rules/0", false)]
    [InlineData(ReadinessRules.Version, true)]
    public async Task ShouldReleaseProgramForNewRunGivenRunThatCanNeverBeComputed(string ruleVersion, bool foreignInputs)
    {
        // Arrange
        await using var provider = ReadinessTestServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var tenant = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var runId = Uuid.CreateVersion4();
        await AdmitAsync(services, tenant, programId, runId, ruleVersion, foreignInputs);

        // Act
        var record = await ReadinessProcesses.RunRunAsync(provider, tenant, programId, runId,
            TestContext.Current.CancellationToken);
        var abort = (await ReadinessProcesses.StepAsync(provider, ReadinessEffects.RunProcessName, record, "abort",
            nameof(AbortReadinessRun), null))!;
        var failed = await reader.HydrateAsync(new ProgramReadiness(tenant, programId), TestContext.Current.CancellationToken);
        var repeated = await ReadinessProcesses.SendReceiverAsync(provider, abort);
        var nextId = Uuid.CreateVersion4();
        await AdmitAsync(services, tenant, programId, nextId, ReadinessRules.Version, false);
        var next = await reader.HydrateAsync(new ProgramReadiness(tenant, programId), TestContext.Current.CancellationToken);
        var history = await ReadinessHistory.ReadAsync(services.GetRequiredService<IDomainEventReader>(), next,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        var fact = Assert.IsType<ReadinessAssessmentFailed>(failed.Latest);
        Assert.Contains("frozen run", fact.Reason, StringComparison.Ordinal);
        Assert.Equal(runId, fact.Operation.RootOperationId);
        Assert.Null(failed.PendingAdoption);
        Assert.Equal(2, failed.Revision);
        Assert.Equal(NativeFactReference.Of(failed.Stream, fact),
            Assert.IsType<ReceiverOutcome.Replayed>(repeated.Value).Fact);
        Assert.Equal(nextId, next.PendingAdoption!.Operation.RootOperationId);
        Assert.Equal(2, next.AdoptionGeneration);
        Assert.Equal(3, history.Count);
    }

    [Fact]
    public async Task ShouldCancelDecisionAndSettleHeldPlanGivenLaterPlanChangedBeforeItWasHeld()
    {
        // Arrange
        await using var provider = ReadinessTestServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var executor = services.GetRequiredService<IAggregateExecutor>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var tenant = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var assessment = Uuid.CreateVersion4();
        var runner = Uuid.CreateVersion4();
        ReadinessGapView[] gaps =
        [
            new(Uuid.CreateVersion4(), "missing_input", "risks", "risk_reviewed", "Review risks.", []),
            new(Uuid.CreateVersion4(), "missing_input", "evidence", "evidence_reviewed", "Collect evidence.", []),
        ];
        await ProgramManagementServices.SeedAsync(provider, new ProgramRules(tenant, programId), program =>
        {
            Assert.Null(program.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null), runner, "Runner", Now));
            return Result.Success;
        });
        await ReadinessSeed.AdoptAsync(reader, executor, content, tenant, programId, assessment,
            new ReadinessEvaluation([], [], gaps, new string('a', 64)), Now, runner, Now);
        foreach (var gap in gaps)
            await ReadinessSeed.PlanAsync(reader, executor, content, tenant, programId, gap.GapId, runner,
                new DateOnly(2027, 1, 1), "Close the gap.", runner, Now);
        var request = new DecideReadiness(Uuid.CreateVersion4(), tenant, programId, assessment, 2,
            ProgramReadiness.DoNotProceed, "Continue remediation.");
        var admitted = await services.GetRequiredService<IRequestBus>().DispatchAsync(request,
            new RequestDispatchContext(ProgramManagementServices.Actor(Uuid.CreateVersion4()),
                new HttpInvocation("PUT", "/synthetic/readiness", "/synthetic/readiness", "readiness-refusal")),
            CancellationToken.None);
        Assert.True(admitted.IsSuccess, admitted.Error?.Message);
        var started = await ReadinessProcesses.StartDecisionAsync(provider, tenant, programId, request.CommandId,
            TestContext.Current.CancellationToken);
        var changed = gaps.Single(gap => ReadinessEffects.GapKey(tenant, programId, gap.GapId) == started.Targets[^1]);
        await ReadinessSeed.PlanAsync(reader, executor, content, tenant, programId, changed.GapId, runner,
            new DateOnly(2027, 2, 1), "Changed after admission.", runner, Now.AddMinutes(1));

        // Act
        var record = await ReadinessProcesses.RunDecisionAsync(provider, tenant, programId, request.CommandId,
            TestContext.Current.CancellationToken);
        var program = await reader.HydrateAsync(new ProgramReadiness(tenant, programId, request.CommandId),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        var canceled = Assert.IsType<ReadinessDecisionCanceled>(program.TerminalDecision(request.CommandId));
        var proof = await content.ReadJsonAsync<ReadinessDecisionFailureProof>(tenant.ToString(), canceled.SourceProofs!,
            TestContext.Current.CancellationToken);
        Assert.Equal(changed.GapId, proof.GapId);
        Assert.Null(program.PendingDecision);
        Assert.Null(program.DecisionOf(assessment));
        foreach (var gap in gaps)
            Assert.False((await reader.HydrateAsync(new ReadinessGapPlan(tenant, programId, gap.GapId),
                TestContext.Current.CancellationToken)).Uses.HasActiveUse);
    }

    static async Task AdmitAsync(IServiceProvider services, Uuid tenant, Uuid programId, Uuid runId, string ruleVersion,
        bool foreignInputs)
    {
        var content = services.GetRequiredService<IImmutableContentStore>();
        var member = Uuid.CreateVersion4();
        var current = await services.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ProgramReadiness(tenant, programId, runId));
        var provenance = ReadinessContent.Provenance(runId, nameof(RunReadinessAssessment), current.Stream,
            ActorReference.ForMember(member, "Runner"), (ulong)current.Revision, new string('a', 64), Now);
        var unread = await ReadinessContent.WriteAsync(content, tenant, "unread.v1", "unread", CancellationToken.None);
        var cuts = await ImmutableSelectionManifests.WriteAsync<AuthoritativeReadCut>(content, tenant.ToString(),
            Uuid.CreateVersion4(), "authoritative-read-cut.v1", [], SelectionOrder.Authored);
        var inputs = await ReadinessContent.WriteAsync(content, tenant, ReadinessInputSnapshot.Schema,
            new ReadinessInputSnapshot(foreignInputs ? Uuid.CreateVersion4() : programId, Now, null, null, unread, unread,
                unread, unread, cuts), CancellationToken.None);
        var intent = await ReadinessContent.WriteAsync(content, tenant, ReadinessRunIntent.Schema,
            new ReadinessRunIntent(ReadinessContent.Header(provenance, Now), programId, runId, (ulong)current.Revision,
                (ulong)current.AdoptionGeneration + 1, ruleVersion, Now, inputs, member), CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, tenant.ToString(),
            await ReadinessContent.AcceptedResponseAsync(content, tenant, runId, "/operations/{operation_id}", Now,
                CancellationToken.None));
        var admitted = await services.GetRequiredService<IAggregateExecutor>().ExecuteAsync(
            new ProgramReadiness(tenant, programId, runId),
            (ProgramReadiness readiness) => AggregateOutcome.Commit(readiness.RequestRun(provenance, intent, first)),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(admitted.IsSuccess, admitted.Error?.Message);
    }
}

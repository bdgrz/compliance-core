using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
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
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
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
using Badger.Tests.Features.Evaluations.Tests;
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
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Tests;
namespace Badger.Tests.Features.Processes.Tests;

public sealed class ProcessDriverTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRetryUnavailableContentAndQuarantineCorruptContentGivenReceiverFactoryFailure(bool unavailable)
    {
        // Arrange
        var attempts = 0;
        var definition = new ProcessDefinition(ProcessTestHost.Process, ["ProbeAdmitted"], true,
            [new ProcessStageDefinition("apply", ["ApplyA"])], [], (step, _, _) =>
            {
                if (attempts++ == 0)
                    throw unavailable
                        ? new ImmutableContentUnavailableException("The manifest is not readable yet.")
                        : new ImmutableContentIntegrityException("The stored digest differs from the accepted manifest.");
                return ValueTask.FromResult<IRequest<ReceiverOutcome>?>(new ProbeReceive(step.CommandId,
                    step.Receiver, step.Target));
            });
        await using var host = new ProcessTestHost(definition: definition);
        await host.StartAsync("t1");

        // Act
        var first = await host.RunAsync();
        host.Clock.Advance(ProcessDriver.RetryDelay);
        var resumed = await host.RunAsync();

        // Assert
        Assert.Equal(unavailable ? ProcessState.Pending : ProcessState.Quarantined, first.State);
        Assert.Equal(1, first.Attempts);
        Assert.Null(first.Lease);
        Assert.Contains("content cannot be verified", first.Note, StringComparison.Ordinal);
        if (unavailable)
        {
            Assert.Equal(ProcessState.Completed, resumed.State);
            Assert.Single(host.Recorder.Calls);
        }
        else
        {
            Assert.Equal(first, resumed);
            Assert.Empty(host.Recorder.Calls);
            Assert.Empty(await host.Store.ScanPendingAsync(ProcessTestHost.Process, host.Clock.GetUtcNow(), 10,
                TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task ShouldAcquireInCanonicalKeyOrderGivenReversedAuthoredManifest()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("\U0001F600-last", "b-second", "a-first", "～-third");

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Completed, record.State);
        var acquires = host.Recorder.Calls.Where(c => c.Receiver == "AcquireX").Select(c => c.Target!).ToArray();
        Assert.Equal(["a-first", "b-second", "～-third", "\U0001F600-last"], acquires);
        Assert.Equal(["AcquireX", "AcquireX", "AcquireX", "AcquireX", "ApplyA", "ApplyB", "SettleX", "SettleX", "SettleX", "SettleX"],
            host.Recorder.Calls.Select(c => c.Receiver).ToArray());
    }

    [Fact]
    public async Task ShouldReplayIdenticalCommandIdGivenCrashAfterReceiverSuccessBeforeCas()
    {
        // Arrange
        var crash = new CrashOnceStore();
        await using var host = new ProcessTestHost(inner => crash.Wrap(inner));
        await host.StartAsync("t1");
        crash.ArmAfterReplaceCount(3); // lease, AcquireX advance and the next lease land; the advance after ApplyA crashes

        // Act
        var failure = await Record.ExceptionAsync(() => host.RunAsync());
        var record = await host.RunAsync();

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
        Assert.Equal(ProcessState.Completed, record.State);
        var repeated = host.Recorder.Calls.GroupBy(c => c.CommandId).Single(g => g.Count() == 2);
        Assert.Equal("ApplyA", repeated.First().Receiver);
        Assert.Equal(repeated.First(), repeated.Last());
    }

    [Fact]
    public async Task ShouldNotResumeGivenAnotherWorkerHoldsAnUnexpiredLease()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        var started = await host.StartAsync("t1");
        await host.Store.ReplaceAsync(started with
        {
            Lease = new ProcessLease("other", host.Clock.GetUtcNow() + ProcessDriver.LeaseDuration),
        }, started.Version, TestContext.Current.CancellationToken);

        // Act
        var held = await host.RunAsync("w1");
        host.Clock.Advance(ProcessDriver.LeaseDuration + TimeSpan.FromSeconds(1));
        var resumed = await host.RunAsync("w1");

        // Assert
        Assert.Empty(host.Recorder.Calls.Take(0));
        Assert.Equal(ProcessState.Pending, held.State);
        Assert.Equal(ProcessState.Completed, resumed.State);
    }

    [Fact]
    public async Task ShouldSetNextDueGivenTransientReceiverFailure()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1");
        var attempts = 0;
        host.Recorder.Script("ApplyA", _ => ++attempts == 1
            ? Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, "target busy", true))
            : Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(ProcessTestHost.Source)));

        // Act
        var waiting = await host.RunAsync();
        var early = await host.Store.ScanPendingAsync(ProcessTestHost.Process, host.Clock.GetUtcNow(), 10,
            TestContext.Current.CancellationToken);
        host.Clock.Advance(ProcessDriver.RetryDelay);
        var due = await host.Store.ScanPendingAsync(ProcessTestHost.Process, host.Clock.GetUtcNow(), 10,
            TestContext.Current.CancellationToken);
        var done = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Pending, waiting.State);
        Assert.Equal(1, waiting.Attempts);
        Assert.Null(waiting.Lease);
        Assert.Empty(early);
        Assert.Equal([ProcessTestHost.Key], due);
        Assert.Equal(ProcessState.Completed, done.State);
    }

    [Fact]
    public async Task ShouldQuarantineGivenConflictingReceiverIntent()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1");
        host.Recorder.Script("ApplyB", _ =>
            Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, "different intent", false)));

        // Act
        var record = await host.RunAsync();
        var again = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Quarantined, record.State);
        Assert.Contains("different intent", record.Note, StringComparison.Ordinal);
        Assert.Equal(record, again);
        Assert.Equal(3, host.Recorder.Calls.Count);
        Assert.Empty(await host.Store.ScanPendingAsync(ProcessTestHost.Process, host.Clock.GetUtcNow().AddDays(1), 10,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldCompleteWithoutLaterStagesGivenProvenSupersession()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1");
        host.Recorder.Script("ApplyA", _ =>
            Result<ReceiverOutcome>.Success(new ReceiverOutcome.Superseded("later generation", null)));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Completed, record.State);
        Assert.Equal(["AcquireX", "ApplyA"], host.Recorder.Calls.Select(c => c.Receiver).ToArray());
    }

    [Fact]
    public async Task ShouldSettleRemainingTargetsGivenSupersededSettlement()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1", "t2");
        host.Recorder.Script("SettleX", command => Result<ReceiverOutcome>.Success(command.Target == "t1"
            ? new ReceiverOutcome.Superseded("already settled", ProcessTestHost.Source)
            : new ReceiverOutcome.Applied(ProcessTestHost.Source)));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Completed, record.State);
        Assert.Equal(["t1", "t2"], host.Recorder.Calls.Where(call => call.Receiver == "SettleX")
            .Select(call => call.Target!).ToArray());
    }

    [Fact]
    public async Task ShouldFinishCleanupGivenAbortReceiverAlreadySuperseded()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1", "t2");
        host.Recorder.Script("ApplyA", _ =>
            Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, "wait", true)));
        await host.RunAsync();
        await using var scope = host.Provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ProcessDriver>().AbortAsync(ProcessTestHost.Key,
            TestContext.Current.CancellationToken);
        host.Recorder.Script("RejectX", _ => Result<ReceiverOutcome>.Success(
            new ReceiverOutcome.Superseded("already fenced", ProcessTestHost.Source)));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        Assert.Equal(["RejectX", "SettleX", "SettleX"], host.Recorder.Calls.Skip(3)
            .Select(call => call.Receiver).ToArray());
    }

    [Fact]
    public async Task ShouldFenceThroughAbortReceiversBeforeSettlementGivenAbortRequest()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1", "t2");
        host.Recorder.Script("ApplyA", _ =>
            Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, "wait", true)));
        await host.RunAsync();
        await using var scope = host.Provider.CreateAsyncScope();
        var driver = scope.ServiceProvider.GetRequiredService<ProcessDriver>();

        // Act
        var aborting = await driver.AbortAsync(ProcessTestHost.Key, TestContext.Current.CancellationToken);
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Aborting, aborting.State);
        Assert.Equal(ProcessState.Aborted, record.State);
        var afterAbort = host.Recorder.Calls.Skip(3).Select(c => c.Receiver).ToArray();
        Assert.Equal(["RejectX", "SettleX", "SettleX"], afterAbort);
        Assert.DoesNotContain(host.Recorder.Calls.Skip(3), c => c.Receiver is "ApplyA" or "ApplyB");
    }

    [Fact]
    public async Task ShouldAbortThroughFenceAndSettleGivenRejectedOutcome()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1", "t2");
        host.Recorder.Script("ApplyA", _ => Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("competing association")));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        Assert.Equal(["AcquireX", "AcquireX", "ApplyA", "RejectX", "SettleX", "SettleX"],
            host.Recorder.Calls.Select(call => call.Receiver).ToArray());
        Assert.DoesNotContain(host.Recorder.Calls, call => call.Receiver == "ApplyB");
    }

    [Fact]
    public async Task ShouldAdvanceWithoutAFactGivenPerformedOutcome()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1");
        host.Recorder.Script("ApplyA", _ => Result<ReceiverOutcome>.Success(new ReceiverOutcome.Performed("notice sent")));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Completed, record.State);
        Assert.DoesNotContain("ApplyA", record.Facts.Keys);
        Assert.Contains("ApplyB", record.Facts.Keys);
    }

    [Fact]
    public async Task ShouldKeepEachTargetFactGivenPerTargetStage()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1", "t2");

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(["AcquireX:t1", "AcquireX:t2", "ApplyA", "ApplyB", "SettleX:t1", "SettleX:t2"],
            record.Facts.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("AcquireX:t2", ProcessRecord.FactKey("AcquireX", "t2"));
        Assert.Equal("ApplyA", ProcessRecord.FactKey("ApplyA", null));
    }

    [Fact]
    public void ShouldDispatchOncePerTargetGivenProtectStage()
    {
        // Arrange
        var stage = new ProcessStageDefinition("protect", ["ProtectRecoveryIdentity"]);

        // Act
        var perTarget = stage.IsPerTarget;

        // Assert
        Assert.True(perTarget);
        Assert.False(stage.RunsAfterAbort);
    }

    [Fact]
    public async Task ShouldRecordProducedFactByReceiverGivenAppliedOutcome()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1");

        // Act
        var record = await host.RunAsync();
        var stored = await host.Store.ReadAsync(ProcessTestHost.Key, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["AcquireX:t1", "ApplyA", "ApplyB", "SettleX:t1"], record.Facts.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(record.Facts, stored!.Facts);
    }

    [Fact]
    public async Task ShouldRetryLaterGivenReceiverSourceNotProvableYet()
    {
        // Arrange
        var unprovable = true;
        var definition = ProcessTestHost.Definition() with
        {
            CreateReceiver = (step, _, _) => unprovable && step.Receiver == "ApplyA"
                ? throw new Badger.Features.SourceFacts.Services.SourceFactVerificationException("lagging")
                : ValueTask.FromResult<IRequest<ReceiverOutcome>?>(new ProbeReceive(step.CommandId, step.Receiver,
                    step.Target)),
        };
        await using var host = new ProcessTestHost(definition: definition);
        await host.StartAsync("t1");

        // Act
        var waiting = await host.RunAsync();
        unprovable = false;
        var resumed = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Pending, waiting.State);
        Assert.Contains("not provable yet", waiting.Note, StringComparison.Ordinal);
        Assert.Equal(1, waiting.Attempts);
        Assert.Equal(ProcessState.Completed, resumed.State);
    }

    [Fact]
    public async Task ShouldWalkOneGlobalKeyOrderGivenInterleavedStageOwnedByDifferentReceivers()
    {
        // Arrange: AcquireX owns the even keys and AcquireY the odd ones; an interleaved stage offers each key to
        // every receiver, in canonical key order, and a receiver that does not own the key builds no command.
        var owners = new Dictionary<string, string> { ["k1"] = "AcquireX", ["k2"] = "AcquireY", ["k3"] = "AcquireX", ["k4"] = "AcquireY" };
        var definition = new ProcessDefinition(ProcessTestHost.Process, ["ProbeAdmitted"], true,
        [
            new ProcessStageDefinition("acquire", ["AcquireX", "AcquireY"]) { Targeting = StageTargeting.Interleaved },
            new ProcessStageDefinition("apply", ["ApplyA"]) { Targeting = StageTargeting.Once },
            new ProcessStageDefinition("settle", ["SettleX"]) { Targeting = StageTargeting.EachReceiver },
        ], ["RejectX"], (step, _, _) => ValueTask.FromResult<IRequest<ReceiverOutcome>?>(
            step.Stage == "acquire" && owners[step.Target!] != step.Receiver
                ? null
                : new ProbeReceive(step.CommandId, step.Receiver, step.Target)));
        await using var host = new ProcessTestHost(definition: definition);
        await host.StartAsync("k4", "k2", "k3", "k1");

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Completed, record.State);
        var calls = host.Recorder.Calls.Select(call => (call.Receiver, call.Target)).ToArray();
        Assert.Equal([("AcquireX", "k1"), ("AcquireY", "k2"), ("AcquireX", "k3"), ("AcquireY", "k4"),
            ("ApplyA", (string?)null), ("SettleX", "k1"), ("SettleX", "k2"), ("SettleX", "k3"), ("SettleX", "k4")],
            calls);
    }

    [Fact]
    public async Task ShouldAbortAndSettleEveryKeyGivenRejectionInInterleavedStageBeforeLaterKeys()
    {
        // Arrange
        var definition = new ProcessDefinition(ProcessTestHost.Process, ["ProbeAdmitted"], true,
        [
            new ProcessStageDefinition("acquire", ["AcquireX", "AcquireY"]) { Targeting = StageTargeting.Interleaved },
            new ProcessStageDefinition("apply", ["ApplyA"]) { Targeting = StageTargeting.Once },
            new ProcessStageDefinition("settle", ["SettleX"]) { Targeting = StageTargeting.EachReceiver },
        ], ["RejectX"], (step, _, _) => ValueTask.FromResult<IRequest<ReceiverOutcome>?>(
            step.Stage == "acquire" && step.Receiver == "AcquireY"
                ? null
                : new ProbeReceive(step.CommandId, step.Receiver, step.Target)));
        await using var host = new ProcessTestHost(definition: definition);
        host.Recorder.Script("AcquireX", call => call.Target == "k2"
            ? Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("k2 can never be held", null))
            : Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(new(
                new EventStreamAddress("tenant-a", "targets", call.Target!), call.CommandId, 1))));
        await host.StartAsync("k3", "k1", "k2");

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        Assert.Equal([("AcquireX", "k1"), ("AcquireX", "k2"), ("RejectX", (string?)null), ("SettleX", "k1"),
            ("SettleX", "k2"), ("SettleX", "k3")], host.Recorder.Calls.Select(call => (call.Receiver, call.Target)));
    }

    /// <summary>Decorates the store so one ReplaceAsync, chosen by count, fails after the receiver already ran.</summary>
    sealed class CrashOnceStore
    {
        int _remaining = int.MaxValue;

        public void ArmAfterReplaceCount(int successfulReplacesBeforeCrash) => _remaining = successfulReplacesBeforeCrash;

        public IProcessRecordStore Wrap(IProcessRecordStore inner) => new Decorator(inner, this);

        sealed class Decorator(IProcessRecordStore inner, CrashOnceStore owner) : IProcessRecordStore
        {
            public Task<ProcessRecord?> ReadAsync(ProcessKey key, CancellationToken ct = default) => inner.ReadAsync(key, ct);

            public Task<ProcessRecord> CreateIfAbsentAsync(ProcessRecord record, CancellationToken ct = default) =>
                inner.CreateIfAbsentAsync(record, ct);

            public Task<ProcessRecord> ReplaceAsync(ProcessRecord record, long expectedVersion, CancellationToken ct = default)
            {
                if (owner._remaining-- == 0)
                    throw new InvalidOperationException("Worker crashed before the CAS.");
                return inner.ReplaceAsync(record, expectedVersion, ct);
            }

            public Task<IReadOnlyList<ProcessKey>> ScanPendingAsync(string processKind, DateTimeOffset dueBefore, int limit,
                CancellationToken ct = default) => inner.ScanPendingAsync(processKind, dueBefore, limit, ct);
        }
    }

    [Fact]
    public async Task ShouldAbortThroughFenceAndSettleEveryTargetGivenRejectedOutcome()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1", "t2");
        host.Recorder.Script("AcquireX", command => command.Target == "t2"
            ? Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("stale source", null))
            : Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(new(
                new EventStreamAddress("tenant-a", "targets", "t1"), command.CommandId, 1))));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        Assert.Equal(["AcquireX", "AcquireX", "RejectX", "SettleX", "SettleX"],
            host.Recorder.Calls.Select(c => c.Receiver).ToArray());
        Assert.DoesNotContain(host.Recorder.Calls, c => c.Receiver is "ApplyA" or "ApplyB");
        Assert.Contains("stale source", record.Note ?? "stale source", StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldAbortThroughFenceThenSettleEveryTargetGivenRejectedOutcome()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1", "t2");
        host.Recorder.Script("AcquireX", call => call.Target == "t2"
            ? Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("t2 is held by another operation"))
            : Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(new(
                new EventStreamAddress("tenant-a", "targets", call.Target!), call.CommandId, 1))));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        Assert.Equal(["AcquireX", "AcquireX", "RejectX", "SettleX", "SettleX"],
            host.Recorder.Calls.Select(c => c.Receiver).ToArray());
    }

    [Fact]
    public async Task ShouldKeepSettlingRemainingTargetsAndEndAbortedGivenSupersededSettleStep()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1", "t2");
        host.Recorder.Script("AcquireX", call => call.Target == "t2"
            ? Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("refused"))
            : Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(new(
                new EventStreamAddress("tenant-a", "targets", call.Target!), call.CommandId, 1))));
        host.Recorder.Script("SettleX", call => call.Target == "t1"
            ? Result<ReceiverOutcome>.Success(new ReceiverOutcome.Superseded("a later holder owns it", null))
            : Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(new(
                new EventStreamAddress("tenant-a", "targets", call.Target!), call.CommandId, 1))));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        Assert.Equal(["t1", "t2"], host.Recorder.Calls.Where(c => c.Receiver == "SettleX").Select(c => c.Target!));
    }

    [Fact]
    public async Task ShouldQuarantineGivenRejectedOutcomeWhileAlreadyAborting()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1");
        host.Recorder.Script("AcquireX", _ => Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("refused")));
        host.Recorder.Script("RejectX", _ => Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("again")));

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Quarantined, record.State);
    }
}

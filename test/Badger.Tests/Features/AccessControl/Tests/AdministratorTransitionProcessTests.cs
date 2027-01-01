using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

/// <summary>
///     The ordered administrator transition process and its eight receivers: the registered definition equals the
///     runtime contract fixture, exactly one apply receiver runs per guard fact, and each receiver replays, supersedes, waits
///     or refuses as the receiver contract says.
/// </summary>
public sealed class AdministratorTransitionProcessTests
{
    [Fact]
    public void ShouldEqualRuntimeContractGivenRegisteredAdministratorTransitionProcess()
    {
        // Arrange
        using var document = RuntimeProcessContracts.Read();
        var entry = document.RootElement.GetProperty("processes").EnumerateArray()
            .Single(process => process.GetProperty("process").GetString() == AdministratorTransitionProcess.Name);

        // Act
        var definition = AdministratorTransitionProcess.Definition;

        // Assert
        Assert.True(definition.Ordered);
        Assert.Equal(entry.GetProperty("rootSourceEvents").EnumerateArray().Select(root => root.GetString()),
            definition.RootSourceEvents);
        Assert.Equal(entry.GetProperty("stages").EnumerateArray().Select(stage => stage.GetProperty("stage").GetString()),
            definition.Stages.Select(stage => stage.Stage));
        Assert.Equal(entry.GetProperty("stages").EnumerateArray().Select(stage => stage.GetProperty("receivers")
                .EnumerateArray().Select(receiver => receiver.GetString()).ToArray()),
            definition.Stages.Select(stage => stage.Receivers.ToArray()));
        Assert.Empty(definition.Abort);
        Assert.Empty(entry.GetProperty("abort").EnumerateArray());
    }

    [Theory]
    [InlineData("suspend", new[] { AdministratorReceivers.ApplyMemberWithdrawal, AdministratorReceivers.CompleteAdministratorWithdrawal })]
    [InlineData("remove", new[] { AdministratorReceivers.ApplyAdministratorAssignmentWithdrawal, AdministratorReceivers.CompleteAdministratorWithdrawal })]
    [InlineData("reinstate", new[] { AdministratorReceivers.ApplyMemberRestoration, AdministratorReceivers.CompleteAdministratorRestoration })]
    [InlineData("assign", new[] { AdministratorReceivers.ApplyAdministratorAssignmentRestoration, AdministratorReceivers.CompleteAdministratorRestoration })]
    [InlineData("neutral-member", new[] { AdministratorReceivers.ApplyNeutralMemberSourceMutation })]
    [InlineData("neutral-assignment", new[] { AdministratorReceivers.ApplyNeutralAdministratorAssignmentMutation })]
    public async Task ShouldRunExactlyOneApplyReceiverGivenTransitionKind(string route, string[] expected)
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var (first, second) = (await host.AddAdministratorAsync(), await host.AddAdministratorAsync());
        var member = await host.AddMemberAsync();
        Uuid operation;
        switch (route)
        {
            case "suspend":
                operation = (await host.SuspendAsync(first, second)).Value!.OperationId;
                break;
            case "remove":
                operation = (await host.RemoveAsync(first, second)).Value!.OperationId;
                break;
            case "reinstate":
                await Complete(host, await host.SuspendAsync(first, second));
                operation = (await host.ReinstateAsync(first, second)).Value!.OperationId;
                break;
            case "assign":
                await Complete(host, await host.RemoveAsync(first, second));
                operation = (await host.AssignAsync(first, second)).Value!.OperationId;
                break;
            case "neutral-member":
                operation = (await host.SuspendAsync(first, member)).Value!.OperationId;
                break;
            default:
                var pinned = await host.AddMemberAsync();
                await Complete(host, await host.SuspendAsync(first, pinned));
                var team = host.AdministratorsTeamId;
                await host.SeedAsync(new TeamMember(host.TenantId, team, member.MemberId),
                    assignment => assignment.Assign(member.EpisodeId));
                operation = (await host.RemoveAsync(first, member)).Value!.OperationId;
                break;
        }

        // Act
        var record = await host.DriveAsync(operation);

        // Assert
        Assert.Equal(ProcessState.Completed, record.State);
        Assert.Equal(expected.Order(StringComparer.Ordinal), record.Facts.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ShouldReturnReplayedGivenRepeatedReceiverCommand()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var (first, second) = (await host.AddAdministratorAsync(), await host.AddAdministratorAsync());
        var operation = (await host.SuspendAsync(first, second)).Value!.OperationId;
        var record = await host.PrepareProcessAsync(operation);
        var apply = await host.CommandAsync(record, AdministratorReceivers.ApplyMemberWithdrawal);

        // Act
        var applied = await host.SendAsync(apply);
        var replayed = await host.SendAsync(apply);
        var completed = await host.DriveAsync(operation);
        var complete = await host.CommandAsync(completed, AdministratorReceivers.CompleteAdministratorWithdrawal);
        var completionReplay = await host.SendAsync(complete);

        // Assert
        var fact = Assert.IsType<ReceiverOutcome.Applied>(applied.Value).Fact;
        Assert.Equal(fact, Assert.IsType<ReceiverOutcome.Replayed>(replayed.Value).Fact);
        Assert.Equal(ProcessState.Completed, completed.State);
        Assert.IsType<ReceiverOutcome.Replayed>(completionReplay.Value);
        Assert.Single((await host.FactsAsync((await host.MemberAsync(second)).Stream)).OfType<MemberSuspended>());
        Assert.Single((await host.GuardFactsAsync()).OfType<TenantManagerWithdrawalCompleted>());
    }

    [Fact]
    public async Task ShouldNotDuplicateGivenReceiverAppendBeforeCheckpointCrash()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var (first, second) = (await host.AddAdministratorAsync(), await host.AddAdministratorAsync());
        var operation = (await host.SuspendAsync(first, second)).Value!.OperationId;
        var record = await host.PrepareProcessAsync(operation);
        Assert.IsType<ReceiverOutcome.Applied>((await host.SendAsync(
            await host.CommandAsync(record, AdministratorReceivers.ApplyMemberWithdrawal))).Value);

        // Act
        var resumed = await host.ResumeAsync(operation);

        // Assert
        Assert.Equal(ProcessState.Completed, resumed.State);
        Assert.Single((await host.FactsAsync((await host.MemberAsync(second)).Stream)).OfType<MemberSuspended>());
        Assert.Equal(2, resumed.Facts.Count);
    }

    [Fact]
    public async Task ShouldQuarantineGivenMemberChangedAfterAdmission()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var first = await host.AddAdministratorAsync();
        await host.AddAdministratorAsync();
        var member = await host.AddMemberAsync();
        var operation = (await host.SuspendAsync(first, member)).Value!.OperationId;
        await host.SeedAsync(new Member(host.TenantId, member.UserId), source =>
            source.Suspend(first.MemberId, "Alex Admin", AdministratorTransitionHost.At, "Raced past the guard."));

        // Act
        var record = await host.DriveAsync(operation);

        // Assert
        Assert.Equal(ProcessState.Quarantined, record.State);
        Assert.Contains(AdministratorReceivers.ApplyNeutralMemberSourceMutation, record.Note, StringComparison.Ordinal);
        Assert.Single((await host.FactsAsync((await host.MemberAsync(member)).Stream)).OfType<MemberSuspended>());
    }

    [Fact]
    public async Task ShouldConflictGivenChangedIntentForSameEffectKey()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var (first, second) = (await host.AddAdministratorAsync(), await host.AddAdministratorAsync());
        var operation = (await host.SuspendAsync(first, second)).Value!.OperationId;
        var record = await host.PrepareProcessAsync(operation);
        var apply = (ApplyMemberWithdrawal)await host.CommandAsync(record, AdministratorReceivers.ApplyMemberWithdrawal);

        // Act
        var tampered = await host.SendAsync(apply with { Intent = apply.Intent with { Sha256 = new string('0', 64) } });
        var wrongKind = await host.SendAsync(apply with { WithdrawalKind = "deprovision_member" });
        var wrongOperation = await host.SendAsync(apply with { OperationId = Uuid.CreateVersion4() });

        // Assert
        foreach (var result in new[] { tampered, wrongKind, wrongOperation })
        {
            Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
            Assert.False(result.Error.IsTransient);
        }

        Assert.False((await host.MemberAsync(second)).IsSuspended);
    }

    [Fact]
    public async Task ShouldRejectGivenInvalidSourceProof()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var (first, second) = (await host.AddAdministratorAsync(), await host.AddAdministratorAsync());
        var operation = (await host.SuspendAsync(first, second)).Value!.OperationId;
        var record = await host.PrepareProcessAsync(operation);
        var apply = (ApplyMemberWithdrawal)await host.CommandAsync(record, AdministratorReceivers.ApplyMemberWithdrawal);

        // Act
        var forged = await host.SendAsync(apply with { Source = apply.Source with { PayloadSha256 = new string('f', 64) } });
        var elsewhere = await host.SendAsync(apply with { Source = apply.Source with { PhysicalPosition = 7 } });

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, forged.Error!.Kind);
        Assert.False(forged.Error.IsTransient);
        Assert.Equal(RequestErrorKind.Conflict, elsewhere.Error!.Kind);
        Assert.False(elsewhere.Error.IsTransient);
        Assert.False((await host.MemberAsync(second)).IsSuspended);
    }

    [Fact]
    public async Task ShouldRefuseGivenNonSystemPrincipal()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var (first, second) = (await host.AddAdministratorAsync(), await host.AddAdministratorAsync());
        var operation = (await host.SuspendAsync(first, second)).Value!.OperationId;
        var apply = await host.CommandAsync(await host.PrepareProcessAsync(operation),
            AdministratorReceivers.ApplyMemberWithdrawal);

        // Act
        var refused = await host.SendAsync(apply, AdministratorTransitionHost.Actor(first));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, refused.Error!.Kind);
        Assert.False((await host.MemberAsync(second)).IsSuspended);
    }

    [Fact]
    public async Task ShouldRejectTransientlyGivenUnfinishedChangeToSameMember()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var (first, second) = (await host.AddAdministratorAsync(), await host.AddAdministratorAsync());
        var third = await host.AddAdministratorAsync();
        var suspension = await host.SuspendAsync(first, second);

        // Act
        var deprovision = await host.DeprovisionAsync(first, second);
        await host.DriveAsync(suspension.Value!.OperationId);
        var afterwards = await host.DeprovisionAsync(third, second);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, deprovision.Error!.Kind);
        Assert.True(deprovision.Error.IsTransient);
        Assert.True(afterwards.IsSuccess);
        Assert.Equal(2, (await host.GuardFactsAsync()).OfType<TenantManagerWithdrawalAccepted>().Count());
    }

    [Fact]
    public async Task ShouldStartProcessOnlyForOwnKindGivenGuardFactReactor()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var (first, second) = (await host.AddAdministratorAsync(), await host.AddAdministratorAsync());
        var operation = (await host.SuspendAsync(first, second)).Value!.OperationId;
        var record = await host.GuardRecordAsync(operation);
        await using var scope = host.Provider.CreateAsyncScope();
        var reaction = scope.ServiceProvider.GetRequiredService<ProcessRootReaction>();
        var context = AdministratorTransitionHost.ReactionOf<TenantManagerWithdrawalAccepted>(record);

        // Act
        await new AdministratorAssignmentWithdrawalReactor(reaction,
            host.Content).HandleAsync(context, CancellationToken.None);
        var notStarted = await host.ProcessAsync(operation);
        await new AdministratorWithdrawalReactor(reaction, host.Content)
            .HandleAsync(context, CancellationToken.None);
        var started = await host.ProcessAsync(operation);

        // Assert
        Assert.Null(notStarted);
        Assert.NotNull(started);
        Assert.Equal(ProcessState.Completed, started.State);
        Assert.True((await host.MemberAsync(second)).IsSuspended);
    }

    static async Task Complete(AdministratorTransitionHost host, Result<AdministratorTransitionResponse> admitted)
    {
        Assert.True(admitted.IsSuccess, admitted.Error?.Message);
        Assert.Equal(ProcessState.Completed, (await host.DriveAsync(admitted.Value!.OperationId)).State);
    }
}

using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Features.Processes.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Processes.Tests;

public sealed class ProcessStageDefinitionTests
{
    [Theory]
    [InlineData("apply", null, false)]
    [InlineData("apply", true, true)]
    [InlineData("reserve", null, true)]
    [InlineData("reserve", false, false)]
    [InlineData("publish", null, false)]
    public void ShouldDispatchPerTargetGivenStageNameOrExplicitOverride(string stage, bool? perTarget, bool expected)
    {
        // Arrange
        var definition = new ProcessStageDefinition(stage, ["Receiver"], null, perTarget);

        // Act
        var result = definition.IsPerTarget;

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task ShouldDispatchOncePerCanonicalTargetGivenApplyStageOverriddenPerTarget()
    {
        // Arrange
        var definition = new ProcessDefinition("OverrideProcess", ["ProbeAdmitted"], true,
            [new ProcessStageDefinition("apply", ["ApplyA"], PerTarget: true)], [],
            (step, _, _) => ValueTask.FromResult<IRequest<ReceiverOutcome>?>(
                new ProbeReceive(step.CommandId, step.Receiver, step.Target)));
        await using var host = new ProcessTestHost(definition: definition with { Name = ProcessTestHost.Process });
        _ = await host.StartAsync("b", "a");

        // Act
        var run = await host.RunAsync();

        // Assert: both targets were dispatched, in canonical order, by one stage.
        Assert.Equal(ProcessState.Completed, run.State);
        Assert.Equal(["a", "b"], host.Recorder.Calls.Select(call => call.Target));
    }
}

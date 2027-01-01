using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class EngagementForeignChildSettlementTests
{
    [Fact]
    public async Task ShouldRejectForeignMaterializedChildGivenSamePersonalIdentityOnDifferentFirstOwners()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var lead = await host.RegisterStaffAsync();
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        foreach (var id in new[] { first, second })
            Assert.True((await host.SendAsync(new CreateServiceEngagement(host.Tenant, id, 0, IndependenceHost.Draft(lead)))).IsSuccess);
        var command = await PersonalDecisionFacts.AcknowledgementAsync(host, first);
        Assert.True((await host.HttpAsync(command)).IsSuccess);
        var completed = await PersonalDecisionFacts.RunAsync(host.Provider, host.Tenant, first, command.AcknowledgementId);
        Assert.Equal(Badger.Features.Processes.Processes.ProcessState.Completed, completed.State);
        var child = await host.HydrateAsync(new EngagementManagementAcknowledgement(host.Tenant, command.AcknowledgementId));
        var secondCommand = command with { EngagementId = second };
        Assert.True((await host.HttpAsync(secondCommand)).IsSuccess);
        _ = await PersonalDecisionFacts.RunAsync(host.Provider, host.Tenant, second, command.AcknowledgementId);
        var pending = await host.HydrateAsync(new ServiceEngagementIndependence(host.Tenant, second));
        var decision = pending.DecisionOf(command.AcknowledgementId)!;
        Assert.NotNull(decision.Authorized);
        Assert.True(decision.IsPending);
        var before = (await host.EventsAsync<DomainEvent>(pending.Stream)).Count;
        var foreign = new SettleEngagementPersonalDecision(Uuid.CreateVersion4(), NativeFactReference.Of(child.Stream, child.Acknowledged!),
            pending.Stream, command.AcknowledgementId, 1, null, decision.Admitted.Intent, second);

        // Act
        var refused = await PersonalDecisionFacts.SendReceiverAsync(host.Provider, foreign);

        // Assert
        Assert.False(refused.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.False(refused.Error!.IsTransient);
        Assert.Equal(before, (await host.EventsAsync<DomainEvent>(pending.Stream)).Count);
    }
}

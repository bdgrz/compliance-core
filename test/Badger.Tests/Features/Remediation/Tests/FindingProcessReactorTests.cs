using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Reactors;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Remediation.Tests;

/// <summary>The root reactors turn committed admission and closure facts into durable process records.</summary>
public sealed class FindingProcessReactorTests
{
    [Fact]
    public async Task ShouldMaterializeActionExactlyOnceGivenCommittedAdmissionDeliveredTwice()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var raised = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var finding = await fixture.AddActionAsync(raised, fixture.OwnerMemberId, fixture.Today.AddDays(5), "Fix.",
            materialize: false);
        var actionId = finding.CorrectiveActions[0].ActionId;
        var stream = new FindingAggregate(fixture.TenantId, fixture.ProgramId, finding.FindingId).Stream;
        var record = await AdmissionRecordAsync(fixture, stream);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var reactor = new CorrectiveActionMaterializationReactor(scope.ServiceProvider.GetRequiredService<ProcessRootReaction>(),
            scope.ServiceProvider.GetRequiredService<Badger.Features.Content.Contracts.IImmutableContentStore>(),
            scope.ServiceProvider.GetRequiredService<ISourceFactResolver>());
        await new ReactorScenario(new TenantId(fixture.TenantId.ToString())).RunAsync(reactor, TestContext.Current.CancellationToken);

        // Act
        await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<CorrectiveActionAdmitted>(record),
            CancellationToken.None);
        var materialized = await fixture.ActionAsync(finding.FindingId, actionId);
        await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<CorrectiveActionAdmitted>(record),
            CancellationToken.None);
        var again = await fixture.ActionAsync(finding.FindingId, actionId);
        var process = await scope.ServiceProvider.GetRequiredService<IProcessRecordStore>()
            .ReadAsync(await FindingProcesses.MaterializationKey(fixture.Provider, fixture.TenantId, actionId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(materialized.IsMaterialized);
        Assert.Equal(1, materialized.Revision);
        Assert.Equal(materialized.Version, again.Version);
        Assert.Equal(ProcessState.Completed, process!.State);
        Assert.Equal(record.Event.Metadata.EventId, process.Source.EventId);
    }

    [Fact]
    public async Task ShouldCloseFindingExactlyOnceGivenCommittedClosureAcceptanceDeliveredTwice()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await FindingTests.RaiseWithCompletedActionAsync(fixture);
        var close = fixture.Close(finding);
        await PersonalReadinessClosureTransportTests.CloseHttpAsync(fixture.Provider, fixture.ApproverUserId, close);
        var stream = new FindingAggregate(fixture.TenantId, fixture.ProgramId, finding.FindingId).Stream;
        DomainEventRecord? record = null;
        await foreach (var candidate in fixture.Provider.GetRequiredService<IDomainEventReader>().ReadAsync(stream, 0))
            if (candidate.Event is FindingClosureAccepted)
                record = candidate;
        await using var scope = fixture.Provider.CreateAsyncScope();
        var reactor = new FindingClosureReactor(scope.ServiceProvider.GetRequiredService<ProcessRootReaction>(),
            scope.ServiceProvider.GetRequiredService<Badger.Features.Content.Contracts.IImmutableContentStore>(),
            scope.ServiceProvider.GetRequiredService<ISourceFactResolver>());
        await new ReactorScenario(new TenantId(fixture.TenantId.ToString())).RunAsync(reactor, TestContext.Current.CancellationToken);

        // Act
        await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<FindingClosureAccepted>(record!),
            CancellationToken.None);
        var closedOnce = await fixture.FindingStreamAsync(finding.FindingId);
        await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<FindingClosureAccepted>(record!),
            CancellationToken.None);
        var closedTwice = await fixture.FindingStreamAsync(finding.FindingId);
        var process = await scope.ServiceProvider.GetRequiredService<IProcessRecordStore>()
            .ReadAsync(await fixture.ClosureKey(close.CommandId), TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(closedOnce.Closed);
        Assert.Equal(closedOnce.Version, closedTwice.Version);
        Assert.Single((await fixture.FindingHistoryAsync(finding.FindingId)).ClosureHistory);
        Assert.Equal(ProcessState.Completed, process!.State);
        Assert.Single(process.Targets);
    }

    static async Task<DomainEventRecord> AdmissionRecordAsync(OperationsFixture fixture, EventStreamAddress stream)
    {
        await foreach (var candidate in fixture.Provider.GetRequiredService<IDomainEventReader>().ReadAsync(stream, 0))
            if (candidate.Event is CorrectiveActionAdmitted)
                return candidate;
        throw new InvalidOperationException("The admission was not committed.");
    }
}

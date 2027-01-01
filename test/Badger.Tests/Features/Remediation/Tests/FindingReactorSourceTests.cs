using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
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
using Badger.Tests.Features.Processes.Tests;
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
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Reactors;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class FindingReactorSourceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRefuseAlteredNativeTriggerBeforeProcessCreationGivenRealCommittedSource(bool closure)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = closure ? await FindingTests.RaiseWithCompletedActionAsync(fixture)
            : await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        Uuid root;
        if (closure)
        {
            var close = fixture.Close(finding);
            root = close.CommandId;
            await PersonalReadinessClosureTransportTests.CloseHttpAsync(provider, fixture.ApproverUserId, close);
        }
        else
        {
            finding = await fixture.AddActionAsync(finding, fixture.OwnerMemberId, fixture.Today.AddDays(7),
                materialize: false);
            root = Assert.Single(finding.CorrectiveActions).ActionId;
        }
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var events = services.GetRequiredService<IDomainEventReader>();
        var stream = new FindingAggregate(fixture.TenantId, fixture.ProgramId, finding.FindingId).Stream;
        DomainEventRecord? source = null;
        await foreach (var record in events.ReadAsync(stream, 0))
            if (closure && record.Event is FindingClosureAccepted || !closure && record.Event is CorrectiveActionAdmitted)
                source = record;
        Assert.NotNull(source);
        var process = services.GetRequiredService<ProcessRootReaction>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var resolver = services.GetRequiredService<ISourceFactResolver>();
        var checkpoints = new InMemoryProjectionCheckpointStore();
        Result result;

        // Act
        if (closure)
        {
            var actual = Assert.IsType<FindingClosureAccepted>(source.Event);
            var changed = actual with { Operation = actual.Operation with { Episode = "forged_episode" } };
            changed.AttachMetadata(actual.Metadata);
            var altered = new DomainEventRecord(stream, changed, source.ResourceOffset, source.NextCursor);
            var reactor = new FindingClosureReactor(process, content, resolver);
            await new ReactorScenario(new TenantId(fixture.TenantId.ToString())).RunAsync(reactor, TestContext.Current.CancellationToken);
            result = await reactor.HandleAsync(
                AdministratorTransitionHost.ReactionOf<FindingClosureAccepted>(altered), CancellationToken.None);
        }
        else
        {
            var actual = Assert.IsType<CorrectiveActionAdmitted>(source.Event);
            var changed = actual with { Operation = actual.Operation with { Episode = "forged_episode" } };
            changed.AttachMetadata(actual.Metadata);
            var altered = new DomainEventRecord(stream, changed, source.ResourceOffset, source.NextCursor);
            var reactor = new CorrectiveActionMaterializationReactor(process, content, resolver);
            await new ReactorScenario(new TenantId(fixture.TenantId.ToString())).RunAsync(reactor, TestContext.Current.CancellationToken);
            result = await reactor.HandleAsync(
                AdministratorTransitionHost.ReactionOf<CorrectiveActionAdmitted>(altered), CancellationToken.None);
        }
        var name = closure ? FindingClosureEffects.ProcessName : FindingClosureEffects.MaterializationProcessName;
        var recordAfter = await services.GetRequiredService<IProcessRecordStore>().ReadAsync(ProcessKey.ForRoot(name,
            root, NativeFactReference.Of(stream, source.Event)), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error.Kind);
        Assert.False(result.Error.IsTransient);
        Assert.Null(recordAfter);
    }
}

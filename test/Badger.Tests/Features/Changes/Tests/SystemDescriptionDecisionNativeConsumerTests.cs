using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Changes.Reactors;
using Badger.Features.Changes.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
using Badger.Features.SystemDescription.Events;
using Badger.Features.SystemDescription.Handlers;
using Badger.Features.SystemDescription.Models;
using Badger.Features.Tenants.Aggregates;
using SystemDescriptionAggregate = Badger.Features.SystemDescription.Aggregates.SystemDescription;
namespace Badger.Tests.Features.Changes.Tests;

public sealed class SystemDescriptionDecisionNativeConsumerTests
{
    [Fact]
    public async Task ShouldAdvanceCheckpointWithoutChildEffectGivenNoChangeNoOpAcceptance()
    {
        // Arrange
        await using var fixture = new SystemDescriptionNativeFixture();
        var trigger = await SeedNoOpAsync(fixture);
        var scenario = new ReactorScenario(new TenantId(fixture.Tenant.ToString()));
        var stream = new SystemDescriptionAggregate(fixture.Tenant, fixture.Program, fixture.Description).Stream;
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var assessments = new UnusedAssessments();
        var reactor = new SystemDescriptionDecisionReactor(TypedReactionBus.For(scenario), fixture.Reader,
            fixture.Descriptions, fixture.Content, assessments);

        // Act
        await CheckpointedReactor.RunAsync(reactor, checkpoints, SystemDescriptionDecisionReactor.WorkloadName, stream, trigger,
            TestContext.Current.CancellationToken);
        var after = await checkpoints.LoadAsync(Identity(fixture.Tenant), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(0, trigger.ChangeCount);
        Assert.Empty(TypedReactionBus.Sent(scenario));
        Assert.Equal(0, assessments.Reads);
        Assert.NotEqual(ProjectionCheckpoint.Start, after);
    }

    [Fact]
    public async Task ShouldKeepCheckpointGivenForgedNativeDecisionWithCommittedSourceIdentity()
    {
        // Arrange
        await using var fixture = new SystemDescriptionNativeFixture();
        var accepted = await SeedNoOpAsync(fixture);
        var trigger = accepted with { ActorMemberId = Uuid.CreateVersion4() };
        trigger.AttachMetadata(accepted.Metadata);
        var scenario = new ReactorScenario(new TenantId(fixture.Tenant.ToString()));
        var stream = new SystemDescriptionAggregate(fixture.Tenant, fixture.Program, fixture.Description).Stream;
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new SystemDescriptionDecisionReactor(TypedReactionBus.For(scenario), fixture.Reader,
            fixture.Descriptions, fixture.Content, new UnusedAssessments());

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() => CheckpointedReactor.RunAsync(reactor, checkpoints,
            SystemDescriptionDecisionReactor.WorkloadName, stream, trigger, TestContext.Current.CancellationToken));
        var after = await checkpoints.LoadAsync(Identity(fixture.Tenant), TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure.InnerException);
        Assert.Null(failure.Error);
        Assert.Empty(TypedReactionBus.Sent(scenario));
        Assert.Equal(ProjectionCheckpoint.Start, after);
    }

    static CheckpointIdentity Identity(Uuid tenant) =>
        new CheckpointIdentity(SystemDescriptionDecisionReactor.WorkloadName, EventStreamPattern.ForTenant())
            .BindTenant(new TenantId(tenant.ToString()));

    static async Task<SystemDescriptionNoChangeRecorded> SeedNoOpAsync(SystemDescriptionNativeFixture fixture)
    {
        var change = Uuid.CreateVersion4();
        var rules = new SystemDescriptionRules(fixture.Tenant, fixture.Program, fixture.Description);
        var content = SystemDescriptionNativeFixture.Body() with
        {
            PeriodChanges = [new SystemDescriptionPeriodChange(change, false, new string('a', 64))],
        };
        Assert.Null(rules.Create(Uuid.CreateVersion4(), new SystemDescriptionScope("type_ii", Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4()), content,
            RbacIds.Member(fixture.Tenant, fixture.Author), "Author", fixture.Clock.Now));
        await DescriptionSeeds.WriteAsync(fixture.Writer, fixture.Content, rules);
        var handler = new RecordSystemDescriptionNoChangeDecisionHandler(fixture.Operations);
        var request = new RecordSystemDescriptionNoChangeDecision(Uuid.CreateVersion4(), fixture.Tenant, fixture.Program,
            fixture.Description, 1, change, "The exact assessed change does not alter this narrative.", 1);
        Assert.True((await handler.HandleAsync(fixture.Context(request, fixture.Reviewer), CancellationToken.None)).IsSuccess);
        var repeated = request with { CommandId = Uuid.CreateVersion4(), ExpectedRevision = 2 };
        Assert.True((await handler.HandleAsync(fixture.Context(repeated, fixture.Reviewer), CancellationToken.None)).IsSuccess);
        return Assert.IsType<SystemDescriptionNoChangeRecorded>((await fixture.FactsAsync())[^1]);
    }

    sealed class UnusedAssessments : ISystemDescriptionDecisionCorrelationReader
    {
        public int Reads { get; private set; }
        public ValueTask<ComplianceImpactAssessmentCorrelation?> GetCurrentChangeAsync(Uuid tenantId, Uuid programId, Uuid changeId, CancellationToken ct = default)
        {
            Reads++;
            throw new InvalidOperationException("A no-op or forged description source must not inspect change assessments.");
        }
        public ValueTask<ComplianceImpactAssessmentCorrelation?> GetCurrentIncidentAsync(Uuid tenantId, Uuid programId, Uuid incidentId, CancellationToken ct = default)
        {
            Reads++;
            throw new InvalidOperationException("A no-op or forged description source must not inspect incident assessments.");
        }
    }
}

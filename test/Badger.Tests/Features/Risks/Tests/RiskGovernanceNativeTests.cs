using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.Queries;
using Badger.Features.Risks.Reactors;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskGovernanceNativeTests
{
    [Fact]
    public async Task ShouldPreserveEverySemanticTriggerGivenBoundedCurrentOwnerAndLaterAssignments()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("accept");
        await using var provider = fixture.Provider;
        var at = DateTimeOffset.UtcNow;
        for (var index = 0; index < 24; index++)
            await RequestScenario.For(provider).GivenActor(RequestActor.System).When(new RaiseRiskReassessmentTriggers(
                Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, "method_changed", Uuid.CreateVersion4().ToString(),
                at.AddMinutes(index), Uuid.CreateVersion4(), fixture.RiskId), TestContext.Current.CancellationToken).ExpectSuccess();
        var person = await fixture.SeedPersonAsync(fixture.ApproverUserId);
        await fixture.Scenario(fixture.AssessorUserId).When(new AssignRiskOwner(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, fixture.RiskId, 24, person, "Owns every captured trigger."), TestContext.Current.CancellationToken).ExpectSuccess();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var history = scope.ServiceProvider.GetRequiredService<RiskGovernanceReader>();

        // Act
        var owner = await reader.HydrateAsync(new RiskGovernance(fixture.TenantId, fixture.ProgramId, fixture.RiskId), TestContext.Current.CancellationToken);
        var facts = await history.ReadGovernanceFactsAsync(owner, TestContext.Current.CancellationToken);
        var snapshot = await history.ReadRiskAsync(fixture.TenantId, fixture.ProgramId, fixture.RiskId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(25, owner.Revision);
        Assert.Equal(25, facts.Count);
        Assert.Equal(24, snapshot.OpenTriggers(fixture.RiskId, []).Count);
        Assert.Equal(person, snapshot.OwnerOf(fixture.RiskId)!.PersonId);
        Assert.Equal(facts[^1].Metadata.EventId, owner.Latest!.Metadata.EventId);
        Assert.NotNull(owner.Owner);
    }

    [Fact]
    public async Task ShouldFenceTriggerAdmissionGivenAnotherFactChangedTheVerifiedHistoryCut()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("accept");
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var before = await reader.HydrateAsync(new RiskGovernance(fixture.TenantId, fixture.ProgramId, fixture.RiskId), TestContext.Current.CancellationToken);
        var person = await fixture.SeedPersonAsync(fixture.ApproverUserId);
        await fixture.Scenario(fixture.AssessorUserId).When(new AssignRiskOwner(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, fixture.RiskId, 0, person, "Owner wins the append race."), TestContext.Current.CancellationToken).ExpectSuccess();
        var current = await reader.HydrateAsync(new RiskGovernance(fixture.TenantId, fixture.ProgramId, fixture.RiskId), TestContext.Current.CancellationToken);
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var reference = Uuid.CreateVersion4().ToString();
        var id = RiskGovernance.TriggerIdFor(fixture.ProgramId, fixture.RiskId, "method_changed", reference);
        var at = DateTimeOffset.UtcNow;
        var operation = RootOperation.Provenance(Uuid.CreateVersion4(), nameof(RaiseRiskReassessmentTriggers), current.Stream,
            ActorReference.ForSystemProcess("reactor:" + RiskMethodReassessmentReactor.WorkloadName,
                RiskMethodReassessmentReactor.WorkloadName), null, new string('a', 64), at) with
        { FirstOwner = current.Stream };
        var blob = await FindingContent.WriteAsync(content, fixture.TenantId, RiskContent.TriggerSchema,
            new RiskReassessmentTriggerView(id, fixture.RiskId, "method_changed", reference, at), CancellationToken.None);
        var response = await RiskCommands.FreezeUnitAsync(content, fixture.TenantId, CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, fixture.TenantId.ToString(), response.Response, TestContext.Current.CancellationToken);

        // Act
        var rejected = current.RaiseTrigger(operation, id, blob, first, response.Result, before.Revision, before.CommittedStreamPosition);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, rejected.Error?.Kind);
        Assert.True(rejected.Error!.IsTransient);
        Assert.Empty(new AggregateScenario<RiskGovernance>(current).PendingEvents);
        Assert.Equal(1, current.Revision);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldClassifyGovernanceReadFailureGivenMissingOrCorruptImmutableOwner(bool unavailable)
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("accept");
        await using var provider = fixture.Provider;
        var person = await fixture.SeedPersonAsync(fixture.ApproverUserId);
        await fixture.Scenario(fixture.AssessorUserId).When(new AssignRiskOwner(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, fixture.RiskId, 0, person, "Owner body will be unavailable."), TestContext.Current.CancellationToken).ExpectSuccess();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var handler = new GetRiskGovernanceHandler(reader, new RiskGovernanceReader(reader, events,
            new FailedContent(content, unavailable)), TimeProvider.System, scope.ServiceProvider.GetRequiredService<RiskEvaluationReader>());

        // Act
        var result = await handler.HandleAsync(new RequestContext<GetRiskGovernance>(new GetRiskGovernance(fixture.TenantId,
            fixture.ProgramId, fixture.RiskId), new ClaimsPrincipal()), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
    }

    sealed class FailedContent(IImmutableContentStore inner, bool unavailable) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, id, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default) =>
            throw (unavailable ? new ImmutableContentUnavailableException("The owner is unavailable.")
                : new ImmutableContentIntegrityException("The owner is corrupt."));
    }
}

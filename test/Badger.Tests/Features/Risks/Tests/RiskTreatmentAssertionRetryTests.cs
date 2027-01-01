using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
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
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskTreatmentAssertionRetryTests
{
    [Fact]
    public async Task ShouldReplayOriginalProposalGivenMutableRiskSourceUnavailable()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var inner = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var reader = new UnavailableRiskReader(inner);
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var handler = new ProposeRiskControlTreatmentHandler(new NativeOperationExecutor(reader,
            scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(), content), reader,
            scope.ServiceProvider.GetRequiredService<RiskGovernanceReader>(), scope.ServiceProvider.GetRequiredService<ControlActivationSource>(),
            content, TimeProvider.System);
        var request = new ProposeRiskControlTreatment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId,
            0, fixture.ControlId, fixture.ControlVersionId, "The exact control addresses the frozen risk.");
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "bdgrz"), new Claim("sub", fixture.AssessorUserId.ToString()),
            new Claim("email", "assertion@example.test")], "BdgrzSession"));
        var first = await handler.HandleAsync(new RequestContext<ProposeRiskControlTreatment>(request, actor), CancellationToken.None);
        Assert.True(first.IsSuccess, first.Error?.Message);
        reader.Unavailable = true;

        // Act
        var replay = await handler.HandleAsync(new RequestContext<ProposeRiskControlTreatment>(request, actor), CancellationToken.None);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(first.Value, replay.Value);
        Assert.Equal(0, reader.UnavailableReads);
    }

    [Fact]
    public async Task ShouldRefuseScopedTreatmentLookupGivenSameTreatmentIdentityAcrossTwoControls()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var treatment = Uuid.CreateVersion4();
        var member = RbacIds.Member(fixture.TenantId, fixture.AssessorUserId);
        var actor = ActorReference.ForMember(member, "Assessor");
        var at = DateTimeOffset.UtcNow;
        await RiskSeeds.ProposeTreatmentAsync(provider, fixture.TenantId, fixture.ProgramId, fixture.RiskId, treatment,
            fixture.ControlId, fixture.ControlVersionId, "First exact source.", member, actor, at);
        await RiskSeeds.ProposeTreatmentAsync(provider, fixture.TenantId, fixture.ProgramId, fixture.RiskId, treatment,
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), "Second independent owner.", member, actor, at);
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<RiskGovernanceReader>();

        // Act
        var failure = await Assert.ThrowsAsync<ImmutableContentIntegrityException>(() => reader.LocateControlAsync(fixture.TenantId,
            fixture.ProgramId, fixture.RiskId, treatment, TestContext.Current.CancellationToken).AsTask());

        // Assert
        Assert.Contains("ambiguous", failure.Message, StringComparison.Ordinal);
    }

    sealed class UnavailableRiskReader(IAggregateReader inner) : IAggregateReader
    {
        public bool Unavailable { get; set; }
        public int UnavailableReads { get; private set; }
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default) where TAggregate : Aggregate
        {
            if (Unavailable && aggregate is RiskDraft)
            {
                UnavailableReads++;
                return ValueTask.FromResult(aggregate);
            }
            return inner.HydrateAsync(aggregate, ct);
        }
    }
}

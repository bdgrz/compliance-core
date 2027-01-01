using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Independence.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.History;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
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
using Badger.Features.Evidence.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskTreatmentAssertionNativeTests
{
    [Fact]
    public async Task ShouldReadCompleteRejectedHistoryAndReplayOriginalResultsGivenLaterAcceptedSuccessor()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        ProposeRiskControlTreatment? first = null;
        for (var index = 0; index < 24; index++)
        {
            var proposed = Proposal(fixture, index * 2);
            first ??= proposed;
            await fixture.Scenario(fixture.AssessorUserId).When(proposed, TestContext.Current.CancellationToken).ExpectSuccess();
            await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.ApproverUserId,
                new ReviewRiskControlTreatment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId,
                    proposed.CommandId, index * 2 + 1, "reject", "Further support is required."));
        }
        var accepted = Proposal(fixture, 48);
        await fixture.Scenario(fixture.AssessorUserId).When(accepted, TestContext.Current.CancellationToken).ExpectSuccess();
        await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.ApproverUserId,
            new ReviewRiskControlTreatment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId,
                accepted.CommandId, 49, "accept", "The exact historical proposal is independently supported."));
        var retire = new RetireRiskControlTreatment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            fixture.RiskId, accepted.CommandId, 50, "Withdraw the previous assertion.");
        await fixture.Scenario(fixture.AssessorUserId).When(retire, TestContext.Current.CancellationToken).ExpectSuccess();
        var successor = Proposal(fixture, 51);
        await fixture.Scenario(fixture.AssessorUserId).When(successor, TestContext.Current.CancellationToken).ExpectSuccess();
        await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.ApproverUserId,
            new ReviewRiskControlTreatment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId,
                successor.CommandId, 52, "accept", "The successor is independently supported."));
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        var history = scope.ServiceProvider.GetRequiredService<RiskGovernanceReader>();

        // Act
        var replay = await fixture.Scenario(fixture.AssessorUserId).When(first!, TestContext.Current.CancellationToken).ExpectSuccess();
        await fixture.Scenario(fixture.AssessorUserId).When(retire, TestContext.Current.CancellationToken).ExpectSuccess();
        var owner = await reader.HydrateAsync(new RiskTreatmentAssertion(fixture.TenantId, fixture.ProgramId,
            fixture.RiskId, fixture.ControlId), TestContext.Current.CancellationToken);
        var facts = await RiskTreatmentAssertionHistory.ReadAsync(events, owner, TestContext.Current.CancellationToken);
        var views = await history.ComposeTreatmentsAsync(fixture.TenantId, owner, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(first!.CommandId, replay.Value.TreatmentId);
        Assert.Equal(1, replay.Value.Revision);
        Assert.Equal(53, owner.Revision);
        Assert.Equal(53, facts.Count);
        Assert.Equal(26, views.Count);
        Assert.Equal(24, views.Count(view => view.Status == "rejected"));
        Assert.Equal("retired", views.Single(view => view.TreatmentId == accepted.CommandId).Status);
        Assert.Equal(successor.CommandId, owner.Accepted!.TreatmentId);
        Assert.Null(owner.Pending);
        Assert.Equal(facts[^1].Metadata.EventId, owner.Latest!.Metadata.EventId);
    }

    [Fact]
    public async Task ShouldReplayAcceptedReviewWithoutReadingProposalBodyGivenImmutableNarrativeUnavailable()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var proposed = Proposal(fixture, 0);
        await fixture.Scenario(fixture.AssessorUserId).When(proposed, TestContext.Current.CancellationToken).ExpectSuccess();
        var review = new ReviewRiskControlTreatment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId,
            proposed.CommandId, 1, "accept", "Approved independently.");
        await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.ApproverUserId, review);
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var content = new UnavailableProposalContent(scope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var history = new RiskGovernanceReader(reader, scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), content);
        var handler = new ReviewRiskControlTreatmentHandler(new NativeOperationExecutor(reader,
            scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(), content), reader, history,
            scope.ServiceProvider.GetRequiredService<Badger.Features.Independence.Contracts.ISeparationOfDutiesWaiverProofResolver>(), content, TimeProvider.System);
        var context = new Cntryl.Portia.RequestContext<ReviewRiskControlTreatment>(review,
            new RequestDispatchContext(ProgramManagementServices.Actor(fixture.ApproverUserId),
                new HttpInvocation("PUT", "/api/v1/assertion-review", "/api/v1/assertion-review", "assertion-review")));

        // Act
        var replay = await handler.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(0, content.ProposalReads);
        Assert.Equal(2, (await reader.HydrateAsync(new RiskTreatmentAssertion(fixture.TenantId, fixture.ProgramId,
            fixture.RiskId, fixture.ControlId), TestContext.Current.CancellationToken)).Revision);
    }

    static ProposeRiskControlTreatment Proposal(RiskGovernanceHandlerTests.Fixture fixture, long revision) => new(Uuid.CreateVersion4(),
        fixture.TenantId, fixture.ProgramId, fixture.RiskId, revision, fixture.ControlId, fixture.ControlVersionId, "The control treats the exact risk.");

    sealed class UnavailableProposalContent(IImmutableContentStore inner) : IImmutableContentStore
    {
        public int ProposalReads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, id, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            if (reference.Schema == RiskContent.TreatmentSchema)
            {
                ProposalReads++;
                throw new ImmutableContentUnavailableException("The immutable proposal is temporarily unavailable.");
            }
            return inner.ReadVerifiedAsync(realm, reference, ct);
        }
    }
}

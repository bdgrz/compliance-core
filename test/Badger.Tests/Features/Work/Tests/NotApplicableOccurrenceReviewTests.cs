using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Work.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class NotApplicableOccurrenceReviewTests
{
    [Theory]
    [InlineData("approved")]
    [InlineData("deferred")]
    public async Task ShouldRequireIndependentProjectedReviewGivenNotApplicableAttestation(string outcome)
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        await source.PlanAsync(cadence: new ControlCadence("ad_hoc", DueWithinDays: 10));
        var opened = await source.AsAsync(source.OwnerUserId, source.Open("No production changes", source.Today));
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(source, database.ConnectionString);
        var attested = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.OwnerUserId,
            source.Attest(opened, "not_applicable", [], "No production changes occurred in this period."));
        await ProjectAsync(provider, source.TenantId);
        var work = await ReviewWorkAsync(provider, source, source.ReviewerUserId);
        var item = Assert.Single(work.Value.Items);
        var before = await ProgramManagementServices.HydrateAsync(provider,
            new ControlOccurrence(source.TenantId, source.ProgramId, source.ControlId, opened.OccurrenceId));
        // Give the performer ordinary manager authority so refusal proves source SoD, not a missing reviewer role.
        source.Permissions.Managers.Add(source.OwnerMemberId);

        // Act
        var denied = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.OwnerUserId,
            source.Review(attested.Value, outcome), RequestErrorKind.Forbidden);
        var afterDenied = await ProgramManagementServices.HydrateAsync(provider,
            new ControlOccurrence(source.TenantId, source.ProgramId, source.ControlId, opened.OccurrenceId));
        var reviewed = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.ReviewerUserId,
            source.Review(attested.Value, outcome));
        await ProjectAsync(provider, source.TenantId);
        var after = await ReviewWorkAsync(provider, source, source.ReviewerUserId);
        await using var replayDatabase = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        await using var replayProvider = Compose(source, replayDatabase.ConnectionString);
        await ProjectAsync(replayProvider, source.TenantId);
        await ProjectAsync(replayProvider, source.TenantId);
        var replayed = await ReviewWorkAsync(replayProvider, source, source.ReviewerUserId);

        // Assert
        Assert.Equal("submitted", attested.Value.State);
        Assert.Equal("not_applicable", attested.Value.Attestations[0].Result);
        Assert.Equal("No production changes occurred in this period.", attested.Value.Attestations[0].Rationale);
        Assert.Empty(attested.Value.Attestations[0].Evidence);
        Assert.Equal(source.OwnerMemberId, Assert.Single(attested.Value.Attestations).RecorderMemberId);
        Assert.Equal("occurrence_review", item.Kind);
        Assert.Equal(opened.OccurrenceId, item.SourceId);
        Assert.Equal(source.ReviewerMemberId, item.Responsible.Id);
        Assert.Equal("review", item.NextAction);
        Assert.Equal("The member who performed or recorded an attestation cannot review it.", denied.Error!.Message);
        Assert.Equal(before.CommittedStreamPosition, afterDenied.CommittedStreamPosition);
        var decision = Assert.Single(reviewed.Value.Reviews);
        Assert.Equal(attested.Value.Attestations[0].AttestationId, decision.AttestationId);
        Assert.Equal(1, decision.AttestationVersion);
        Assert.Equal(source.ReviewerMemberId, decision.ReviewerMemberId);
        Assert.Equal(outcome == "deferred" ? 1 : 0, after.Value.Items.Count);
        Assert.Equal(after.Value.Counts, replayed.Value.Counts);
        Assert.Equal(after.Value.Items.Select(value => value.WorkItemId), replayed.Value.Items.Select(value => value.WorkItemId));
        Assert.Equal(after.Value.Items.Count, replayed.Value.Items.Select(value => value.WorkItemId).Distinct().Count());
    }

    [Fact]
    public async Task ShouldRetainExactReviewHistoryGivenReturnedNotApplicableCorrection()
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        await source.PlanAsync(cadence: new ControlCadence("ad_hoc", DueWithinDays: 10));
        var opened = await source.AsAsync(source.OwnerUserId, source.Open("Period applicability", source.Today));
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(source, database.ConnectionString);
        var attested = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.OwnerUserId,
            source.Attest(opened, "not_applicable", [], "No changes."));
        await ProjectAsync(provider, source.TenantId);
        var initialWork = Assert.Single((await ReviewWorkAsync(provider, source, source.ReviewerUserId)).Value.Items);
        var returned = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.ReviewerUserId,
            source.Review(attested.Value, "returned"));
        await ProjectAsync(provider, source.TenantId);
        Assert.Empty((await ReviewWorkAsync(provider, source, source.ReviewerUserId)).Value.Items);
        var corrected = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.OwnerUserId,
            new CorrectControlAttestation(Uuid.CreateVersion4(), source.TenantId, source.ProgramId, source.ControlId, opened.OccurrenceId,
                returned.Value.Revision, "not_applicable", DateTimeOffset.UtcNow.AddMinutes(-1), null, null,
                null, "No production changes; staging-only deployment excluded.", [], "Clarified the population."));
        await ProjectAsync(provider, source.TenantId);
        var correctedWork = Assert.Single((await ReviewWorkAsync(provider, source, source.ReviewerUserId)).Value.Items);
        var before = await ProgramManagementServices.HydrateAsync(provider,
            new ControlOccurrence(source.TenantId, source.ProgramId, source.ControlId, opened.OccurrenceId));

        // Act
        var stale = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.ReviewerUserId,
            source.Review(corrected.Value, "approved") with { AttestationId = attested.Value.Attestations[0].AttestationId },
            RequestErrorKind.Conflict);
        var afterDenied = await ProgramManagementServices.HydrateAsync(provider,
            new ControlOccurrence(source.TenantId, source.ProgramId, source.ControlId, opened.OccurrenceId));
        var approved = await PersonalOccurrenceProofTransportTests.HttpAsync(provider, source.ReviewerUserId,
            source.Review(corrected.Value, "approved"));
        await using var replayDatabase = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        await using var replayProvider = Compose(source, replayDatabase.ConnectionString);
        await ProjectAsync(replayProvider, source.TenantId);
        var final = await ReviewWorkAsync(replayProvider, source, source.ReviewerUserId);

        // Assert
        Assert.Equal(initialWork.WorkItemId, correctedWork.WorkItemId);
        Assert.Equal("Review the latest attestation version.", stale.Error!.Message);
        Assert.Equal(before.CommittedStreamPosition, afterDenied.CommittedStreamPosition);
        Assert.Equal(2, approved.Value.Attestations.Count);
        Assert.Equal(WireJson.Of(attested.Value.Attestations[0]), WireJson.Of(approved.Value.Attestations[0]));
        Assert.Equal(attested.Value.Attestations[0].AttestationId, approved.Value.Attestations[1].SupersedesAttestationId);
        Assert.Equal(2, approved.Value.Attestations[1].Version);
        Assert.Equal("not_applicable", approved.Value.Attestations[1].Result);
        Assert.Equal(WireJson.Of(returned.Value.Reviews[0]), WireJson.Of(approved.Value.Reviews[0]));
        Assert.Equal(approved.Value.Attestations[1].AttestationId, approved.Value.Reviews[1].AttestationId);
        Assert.Equal(2, approved.Value.Reviews[1].AttestationVersion);
        Assert.Empty(final.Value.Items);
    }

    static PortiaApplicationProvider Compose(OperationsFixture source, string cassieConnectionString)
    {
        var events = source.Provider.GetRequiredService<IEventStore>();
        return new PortiaApplicationProvider(builder =>
        {
            var services = builder.Services;
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = cassieConnectionString
            }).Build(), developerAuthentication: true);
            services.AddSingleton(events);
            services.AddSingleton<IDomainEventReader>((IDomainEventReader)events);
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton(source.Provider.GetRequiredService<IImmutableContentStore>());
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(source.Permissions));
            services.AddSingleton<IProgramResourceScopeResolver, TestProgramResourceScopeResolver>();
            services.AddSingleton<ITenantActivity, ActiveTenant>();
            services.AddSingleton<ITenantMembershipDirectoryReader, AlwaysMemberDirectory>();
        });
    }

    static async Task<Result<WorkQueueView>> ReviewWorkAsync(IServiceProvider provider, OperationsFixture source, Uuid actor)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new ListWork(source.TenantId, source.ProgramId, "mine", Search: "occurrence_review"),
            new RequestDispatchContext(ProgramManagementServices.Actor(actor), new DirectInvocation()), CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result;
    }

    static async Task ProjectAsync(PortiaApplicationProvider provider, Uuid tenantId) =>
        await provider.RunUntilIdleAsync(new TenantId(tenantId.ToString()), TestContext.Current.CancellationToken);
}

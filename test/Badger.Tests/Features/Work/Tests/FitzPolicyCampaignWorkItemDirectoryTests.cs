using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
using Badger.Features.Work.Rules;
using Badger.Features.Work.Services;
using Badger.Features.Workforce.Rules;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Readers;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Readers;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Readers;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Tests;
namespace Badger.Tests.Features.Work.Tests;

public sealed class FitzPolicyCampaignWorkItemDirectoryTests
{
    static readonly DateOnly Today = new(2026, 10, 5);
    static readonly DateTimeOffset Now = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldProjectPendingCampaignParticipantAsAccountableWorkGivenCampaignLaunch()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var personId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var campaignId = Uuid.CreateVersion4();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var writer = sourceScope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var directory = new FitzPolicyCampaignWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var content = sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var person = new PersonRules(fixture.TenantId, personId);
        var actor = ActorReference.ForMember(fixture.LeadMemberId, "Compliance Lead");
        Assert.True(person.Record("Ada Lovelace", null, actor, Now).IsSuccess);
        Assert.Null(person.CorrelateMembership(1, userId, actor, Now));
        await PersonSeeds.AppendAsync(sourceScope.ServiceProvider, person, TestContext.Current.CancellationToken);
        var launched = await Launched(fixture, content, campaignId, 1);
        var audience = await CampaignFacts.FrozenAsync(content, fixture.TenantId, campaignId,
            new CampaignAudienceEntry(personId, "Ada Lovelace", "employee", "Engineering",
                Today.AddYears(-1), Today.AddDays(7)));

        // Act
        await ProjectAsync(directory, fixture.TenantId, launched, audience);
        var result = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            Today, Today.AddDays(30), null, ct: TestContext.Current.CancellationToken);
        var outsideHorizon = await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, Today, Today.AddDays(6), null, ct: TestContext.Current.CancellationToken);
        var otherProgram = await directory.LoadProgramAsync(fixture.TenantId,
            Uuid.CreateVersion4(), Today, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var otherTenant = await directory.LoadProgramAsync(Uuid.CreateVersion4(),
            fixture.ProgramId, Today, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(PolicyCampaignWork.Acknowledgement, item.Kind);
        Assert.Equal(Uuid.CreateVersion5(campaignId, "participant:" + personId), item.SourceId);
        Assert.Equal(Today.AddDays(7), item.DueOn);
        Assert.Equal("acknowledge", item.NextAction);
        Assert.Equal($"/api/v1/tenants/{fixture.TenantId}/programs/{fixture.ProgramId}/" +
                     $"campaigns/{campaignId}/acknowledgements", item.ActionPath);
        Assert.Equal(new OperatingHolder(OperatingAuthority.MemberHolder,
            RbacIds.Member(fixture.TenantId, userId)), item.Responsible);
        Assert.Equal(Now, item.CreatedAt);
        Assert.Empty(outsideHorizon.Value);
        Assert.Empty(otherProgram.Value);
        Assert.Empty(otherTenant.Value);
        Assert.Equal(2, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
        Assert.Equal(FitzPolicyCampaignWorkItemDirectory.ProjectorName,
            ((IAccountableWorkItemDirectoryReader)directory).ProjectorName);
        Assert.Equal(new ProjectionCheckpoint(new EventCursor("campaign-work-cursor")),
            await directory.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRestoreParticipantWorkGivenWaiverExpiresWithoutFurtherCampaignEvents()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var personId = Uuid.CreateVersion4();
        var campaignId = Uuid.CreateVersion4();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyCampaignWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var content = sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var launched = await Launched(fixture, content, campaignId, 1);
        var audience = await Audience(content, fixture.TenantId, campaignId, personId);
        var waiver = CampaignFacts.Waived(fixture.TenantId, campaignId, personId, "Leave", Today.AddDays(10),
            ActorReference.ForMember(fixture.LeadMemberId, "Compliance Lead"), fixture.LeadMemberId, Now);
        await ProjectAsync(directory, fixture.TenantId, launched, audience, waiver);

        // Act
        var covered = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            Today.AddDays(9), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var expired = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            Today.AddDays(10), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(covered.Value);
        var item = Assert.Single(expired.Value);
        Assert.Equal(Uuid.CreateVersion5(campaignId, "participant:" + personId), item.SourceId);
    }

    [Fact]
    public async Task ShouldKeepAcknowledgementSatisfiedGivenAcknowledgedParticipantLeavesAndRejoins()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var personId = Uuid.CreateVersion4();
        var campaignId = Uuid.CreateVersion4();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyCampaignWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var content = sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var launched = await Launched(fixture, content, campaignId, 1);
        var audience = await Audience(content, fixture.TenantId, campaignId, personId);
        var actor = ActorReference.ForMember(fixture.LeadMemberId, "Compliance Lead");
        var acknowledgement = CampaignFacts.Acknowledged(fixture.TenantId, campaignId, personId, launched.Subject,
            new ActorReference("workforce_person", personId.ToString(), "Ada"), actor, true, Now);
        var removal = await CampaignFacts.AmendedAsync(content, fixture.TenantId, campaignId, 1, Today, actor,
            Now.AddDays(1), new CampaignAudienceAmendment(personId, "Ada Lovelace", "leaver", null, null, null));
        var rejoin = await CampaignFacts.AmendedAsync(content, fixture.TenantId, campaignId, 2, Today.AddDays(2),
            actor, Now.AddDays(2), new CampaignAudienceAmendment(personId, "Ada Lovelace", "joiner", "employee",
                "Engineering", Today.AddDays(20)));
        await ProjectAsync(directory, fixture.TenantId, launched, audience, acknowledgement,
            removal, rejoin);

        // Act
        var result = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            Today.AddDays(3), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task ShouldRemoveTrainingWorkAfterCompletionIsRecordedGivenTrainingCampaign()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var personId = Uuid.CreateVersion4();
        var campaignId = Uuid.CreateVersion4();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyCampaignWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var content = sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var launched = (await Launched(fixture, content, campaignId, 1)) with
        {
            Subject = new CampaignSubject("training", Uuid.CreateVersion4(), "TR-SEC",
                "Security Awareness", 1, "training-hash"),
            AcknowledgementText = null,
        };
        var audience = await Audience(content, fixture.TenantId, campaignId, personId);
        var completed = CampaignFacts.Completed(fixture.TenantId, campaignId, personId, launched.Subject, Today,
            ActorReference.ForMember(fixture.LeadMemberId, "Compliance Lead"), Now);
        await ProjectAsync(directory, fixture.TenantId, launched, audience, completed);

        // Act
        var result = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            Today, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task ShouldRemoveCampaignWorkAfterClosureGivenPendingParticipant()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var personId = Uuid.CreateVersion4();
        var campaignId = Uuid.CreateVersion4();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzPolicyCampaignWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var content = sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var launched = await Launched(fixture, content, campaignId, 1);
        var audience = await Audience(content, fixture.TenantId, campaignId, personId);
        var closed = CampaignFacts.Closed(fixture.TenantId, campaignId, Today, "Period ended",
            ActorReference.ForMember(fixture.LeadMemberId, "Compliance Lead"), Now);
        await ProjectAsync(directory, fixture.TenantId, launched, audience, closed);

        // Act
        var result = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            Today, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task ShouldListProjectedCampaignWithoutDirectCampaignReadGivenCaughtUpProjection()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var campaignId = Uuid.CreateVersion4();
        var personId = Uuid.CreateVersion4();
        var candidate = PolicyCampaignWork.CreateCandidate(fixture.TenantId, fixture.ProgramId,
            campaignId, new CampaignSubject("policy", Uuid.CreateVersion4(), "POL-AC",
                "Access Control Policy", 2, "content-hash"), fixture.ApproverMemberId, Now,
            personId, "Ada Lovelace", Today.AddDays(7), fixture.ApproverMemberId);
        var projected = new CampaignProjection(candidate);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        var consistency = new WorkQueueReadConsistency(events, [projected]);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var queue = new WorkQueueReader(services.GetRequiredService<IAggregateReader>(), services.GetRequiredService<WorkAssignmentReader>(), services.GetRequiredService<ControlReader>(), services.GetRequiredService<PolicyReader>(),
            services.GetRequiredService<OperatingAuthority>(), TimeProvider.System, consistency,
            campaigns: new UnexpectedCampaignDirectory(), accountableWorkItems: [projected],
            operatingReader: services.GetRequiredService<ControlOperationsReader>(),
            mappingReader: services.GetRequiredService<ControlMappingReader>(),
            applicabilityReader: services.GetRequiredService<ApplicabilityReader>(),
            evaluationReader: services.GetRequiredService<ControlEvaluationReader>(),
            riskGovernance: services.GetRequiredService<Badger.Features.Risks.Readers.RiskGovernanceReader>(),
            evidenceRequests: services.GetRequiredService<Badger.Features.Evidence.Readers.EvidenceRequestReader>());
        var actor = new OperationsActor(fixture.ApproverUserId, fixture.ApproverMemberId,
            "Approver");

        // Act
        var result = await queue.ReadAsync(fixture.TenantId, fixture.ProgramId, actor, 30,
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Entries,
            entry => entry.Candidate.Kind == PolicyCampaignWork.Acknowledgement);
    }

    static Task<PolicyCampaignLaunched> Launched(OperationsFixture fixture, IImmutableContentStore content,
        Uuid campaignId, int audienceCount) => CampaignFacts.LaunchedAsync(content, fixture.TenantId,
        fixture.ProgramId, campaignId, new CampaignSubject("policy", Uuid.CreateVersion4(), "POL-AC",
            "Access Control Policy", 2, "content-hash"), PolicyAudience.CoreSecurity, [], Today, Today.AddDays(7),
        "Read and acknowledge", audienceCount,
        ActorReference.ForMember(fixture.LeadMemberId, "Compliance Lead"), fixture.LeadMemberId, Now);

    static Task<PolicyCampaignAudienceFrozen> Audience(IImmutableContentStore content, Uuid tenantId,
        Uuid campaignId, Uuid personId) => CampaignFacts.FrozenAsync(content, tenantId, campaignId,
        new CampaignAudienceEntry(personId, "Ada Lovelace", "employee", "Engineering", Today.AddYears(-1),
            Today.AddDays(7)));

    static async Task ProjectAsync(FitzPolicyCampaignWorkItemDirectory directory,
        Uuid tenantId, params DomainEvent[] events)
    {
        var identity = new CheckpointIdentity(FitzPolicyCampaignWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));
        var cursor = new ProjectionCheckpoint(new EventCursor("campaign-work-cursor"));
        await using var batch = await directory.BeginAsync(
            new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        foreach (var domainEvent in events)
            await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(cursor);
    }

    sealed class CampaignProjection(WorkCandidate candidate) : IAccountableWorkItemDirectoryReader
    {
        public string ProjectorName => "TestPolicyCampaignWorkItems";

        public IReadOnlyCollection<string> ProjectedKinds => PolicyCampaignWork.ProjectedKinds;

        public EventStreamPattern SourcePattern(Uuid tenantId) =>
            EventStreamPattern.ForPattern(tenantId.ToString(), "policy-distribution-campaigns");

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => ValueTask.FromResult(ProjectionCheckpoint.Start);

        public ValueTask<Result<IReadOnlyList<WorkCandidate>>> LoadProgramAsync(Uuid tenantId,
            Uuid programId, CancellationToken ct = default) =>
            ValueTask.FromResult(Result<IReadOnlyList<WorkCandidate>>.Success([candidate]));

        public ValueTask<Result<IReadOnlyList<WorkCandidate>>> LoadProgramAsync(Uuid tenantId,
            Uuid programId, DateOnly today, DateOnly horizon, Uuid? workItemId,
            CancellationToken ct = default) =>
            ValueTask.FromResult(Result<IReadOnlyList<WorkCandidate>>.Success(
                candidate.DueOn is { } dueOn && dueOn > horizon ||
                workItemId is { } wanted && candidate.WorkItemId != wanted ? [] : [candidate]));
    }

    sealed class UnexpectedCampaignDirectory : ICampaignDirectoryReader
    {
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => throw new InvalidOperationException(
            "The campaign source directory should not be read when all campaign work is projected.");

        public ValueTask<Page<CampaignSummaryView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default) =>
            throw new InvalidOperationException(
                "The campaign source directory should not be read when all campaign work is projected.");

        public ValueTask<IReadOnlyList<Uuid>> ListForSubjectAsync(Uuid tenantId, Uuid programId,
            Uuid subjectId, long version, CancellationToken ct = default) =>
            throw new InvalidOperationException(
                "The campaign source directory should not be read when all campaign work is projected.");
    }
}

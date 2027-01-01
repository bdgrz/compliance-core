using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Projections;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.Independence.Tests;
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
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Readers;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.Examinations.Tests;

public sealed class PolicyCommunicationTypeIBaselineSourceContributorTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid PolicyId = Policy.IdFor(TenantId, ProgramId, "POL-COMMS");
    static readonly Uuid RequirementId = TrainingRequirementIdentity.IdFor(TenantId, ProgramId, "TR-SEC");
    static readonly Uuid CampaignId = Uuid.CreateVersion4();
    static readonly Uuid RosterSnapshotId = Uuid.CreateVersion4();
    static readonly Uuid Ada = Uuid.CreateVersion4();
    static readonly Uuid Bob = Uuid.CreateVersion4();
    static readonly Uuid AuthorId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();
    static readonly Uuid ApproverId = Uuid.CreateVersion4();
    static readonly Uuid ManagerId = Uuid.CreateVersion4();
    static readonly DateOnly TypeIDate = new(2027, 3, 31);
    static readonly DateTimeOffset LaunchAt = new(2027, 2, 15, 12, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset AfterTypeIDate = new(2027, 4, 1, 12, 0, 0, TimeSpan.Zero);
    static readonly ActorReference Manager = ActorReference.ForMember(ManagerId, "Manager");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldUseParticipantReceiptPrefixGivenAcknowledgementPayloadTimeDisagrees(bool lateBrokerReceipt)
    {
        // Arrange
        await using var fixture = await PolicyCampaign();
        var cutoff = new DateTimeOffset(2027, 3, 31, 23, 59, 59, TimeSpan.Zero);
        var before = await fixture.Contributor.ReadAsync(Engagement(), fixture.Context, CancellationToken.None);
        Assert.True((await fixture.AcknowledgeAsync(Bob, lateBrokerReceipt ? LaunchAt.AddDays(20) : cutoff.AddDays(1))).IsSuccess);
        var receipts = new ScriptedNativeEventReceipts();
        await foreach (var record in fixture.Events.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString()),
            EventCursor.Start, CancellationToken.None))
            receipts.Record(record, lateBrokerReceipt && record.Event is PolicyAcknowledgementRecorded { PersonId: var person } && person == Bob
                ? cutoff.AddMilliseconds(1) : cutoff);
        var context = fixture.Context with
        {
            RecordedThrough = cutoff,
            ReceiptCut = new RecordedSourceReceiptCut(TenantId, cutoff, fixture.Events, receipts),
        };

        // Act
        var result = await fixture.Contributor.ReadAsync(Engagement(), context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var selected = Assert.Single(result.Value.Sources, source => source.Kind == "policy_communication");
        var opening = Assert.Single(before.Value.Sources, source => source.Kind == "policy_communication");
        if (lateBrokerReceipt)
            Assert.Equal(opening.ContentSha256, selected.ContentSha256);
        else
            Assert.NotEqual(opening.ContentSha256, selected.ContentSha256);
        Assert.Equal(lateBrokerReceipt ? opening.Revision : opening.Revision + 1, selected.Revision);
        Assert.True(receipts.Reads > 0);
    }

    [Fact]
    public async Task ShouldRejectNoncausalReceiptSelectionGivenParticipantResultBeforeExcludedAdmission()
    {
        // Arrange
        await using var fixture = await PolicyCampaign();
        Assert.True((await fixture.AcknowledgeAsync(Bob, LaunchAt.AddDays(20))).IsSuccess);
        var cutoff = new DateTimeOffset(2027, 3, 31, 23, 59, 59, TimeSpan.Zero);
        var records = new List<DomainEventRecord>();
        await foreach (var record in fixture.Events.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString()),
            EventCursor.Start, CancellationToken.None))
            records.Add(record);
        var resultFact = Assert.Single(records.Select(record => record.Event).OfType<PolicyAcknowledgementRecorded>(),
            fact => fact.PersonId == Bob);
        var admissionId = resultFact.Operation.CausationEventId
            ?? throw new InvalidOperationException("The native result has no admission identity.");
        var admission = Assert.Single(records, record => record.Event.Metadata.EventId == admissionId);
        var receipts = new ScriptedNativeEventReceipts();
        foreach (var record in records)
            receipts.Record(record, record.Stream == admission.Stream && record.ResourceOffset >= admission.ResourceOffset
                ? cutoff.AddMilliseconds(1) : cutoff);
        var context = fixture.Context with
        {
            RecordedThrough = cutoff,
            ReceiptCut = new RecordedSourceReceiptCut(TenantId, cutoff, fixture.Events, receipts),
        };

        // Act
        var result = await fixture.Contributor.ReadAsync(Engagement(), context, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.False(result.Error.IsTransient);
    }

    [Fact]
    public async Task ShouldKeepPolicyCommunicationStableGivenAcknowledgementAfterTypeIDate()
    {
        // Arrange
        await using var fixture = await PolicyCampaign();
        var original = await fixture.Contributor.ReadAsync(Engagement(), fixture.Context, CancellationToken.None);
        await fixture.AcknowledgeAsync(Bob, AfterTypeIDate);

        // Act
        var later = await fixture.Contributor.ReadAsync(Engagement(), fixture.Context, CancellationToken.None);
        var direct = await fixture.Contributor.ReadAsync(Engagement(), CancellationToken.None);

        // Assert
        Assert.True(original.IsSuccess, original.Error?.Message);
        Assert.True(later.IsSuccess, later.Error?.Message);
        Assert.True(direct.IsSuccess, direct.Error?.Message);
        Assert.Equal("policy_communications", original.Value.Family);
        var source = Assert.Single(original.Value.Sources);
        var laterSource = Assert.Single(later.Value.Sources);
        Assert.Equal("policy_communication", source.Kind);
        Assert.Equal(CampaignId, source.RecordId);
        Assert.Equal(source.VersionId, laterSource.VersionId);
        Assert.Equal(source.ContentSha256, laterSource.ContentSha256);
        Assert.Equal(source.ContentSha256, Assert.Single(direct.Value.Sources).ContentSha256);
        Assert.Empty(original.Value.Blockers);
        Assert.Empty(later.Value.Blockers);
    }

    [Fact]
    public async Task ShouldCaptureReconciledClosureTotalsGivenClosureBeforeTypeIDate()
    {
        // Arrange
        await using var fixture = await PolicyCampaign();
        await CampaignSeed.CloseAsync(fixture.Provider, TenantId, CampaignId, "The communication review is complete.",
            Manager, new DateTimeOffset(2027, 3, 20, 12, 0, 0, TimeSpan.Zero));

        // Act
        var result = await fixture.Contributor.ReadAsync(Engagement(), fixture.Context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var source = Assert.Single(result.Value.Sources);
        Assert.Equal("policy_communication", source.Kind);
        Assert.Equal(4, source.Revision);
        Assert.Empty(result.Value.ScopeDifferences);
    }

    [Fact]
    public async Task ShouldRejectDifferentCampaignAudienceGivenExactPolicyVersion()
    {
        // Arrange
        await using var fixture = await PolicyCampaign(audienceKind: PolicyAudience.RoleTargeted,
            audienceTeams: ["Finance"]);

        // Act
        var result = await fixture.Contributor.ReadAsync(Engagement(), fixture.Context, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error.Kind);
    }

    [Fact]
    public async Task ShouldCaptureTrainingVersionAsOfTypeIDateGivenLaterRequirementAndCompletion()
    {
        // Arrange
        await using var fixture = await TrainingCampaign();

        // Act
        var original = await fixture.Contributor.ReadAsync(Engagement(), fixture.Context, CancellationToken.None);
        await TrainingSeed.ReviseAsync(fixture.Provider, TenantId, RequirementId, "TR-SEC", 1,
            new TrainingRequirementContent("Security Awareness v2", "Annual course", PolicyAudience.CoreSecurity, null,
                "manual"), Manager, AfterTypeIDate);
        var completed = await CampaignSeed.CompleteAsync(fixture.Provider, TenantId, ProgramId, CampaignId, Bob, 1,
            new DateOnly(2027, 4, 1), "manual", "certificate-b.pdf", Manager, AfterTypeIDate);
        var later = await fixture.Contributor.ReadAsync(Engagement(), fixture.Context, CancellationToken.None);

        // Assert
        Assert.True(completed.IsSuccess, completed.Error?.Message);
        Assert.True(original.IsSuccess, original.Error?.Message);
        Assert.True(later.IsSuccess, later.Error?.Message);
        Assert.Equal("policy_communications", original.Value.Family);
        var requirement = Assert.Single(original.Value.Sources, item => item.Kind == "training_requirement_version");
        Assert.Equal(RequirementId, requirement.RecordId);
        Assert.Equal(Uuid.CreateVersion5(RequirementId, "training_requirement_version_v1:1"), requirement.VersionId);
        var campaign = Assert.Single(original.Value.Sources, item => item.Kind == "policy_communication");
        var laterCampaign = Assert.Single(later.Value.Sources, item => item.Kind == "policy_communication");
        Assert.Equal(campaign.ContentSha256, laterCampaign.ContentSha256);
        Assert.Equal(2, later.Value.Sources.Count);
        Assert.Empty(later.Value.Blockers);
    }

    static ExaminationEngagementView Engagement() => new(TenantId, ProgramId,
        Uuid.CreateVersion4(), "type_i", "Audit Firm", TypeIDate, null, ["security"],
        Uuid.CreateVersion4(), [], "draft", 1, LaunchAt, ManagerId, "Examiner");

    static TypeIBaselineSourceReadContext PolicyContext(PolicyReadSnapshot policy)
    {
        var references = PolicyTypeIBaselineSourceContributor.ReferencesAsOf(TenantId, policy,
            TypeIDate, new DateTimeOffset(TypeIDate.ToDateTime(TimeOnly.MaxValue,
                DateTimeKind.Utc)), out var valid);
        Assert.True(valid);
        return new TypeIBaselineSourceReadContext(Uuid.CreateVersion4(), references);
    }

    static async Task<Fixture> PolicyCampaign(string audienceKind = PolicyAudience.CoreSecurity,
        IReadOnlyList<string>? audienceTeams = null)
    {
        var fixture = new Fixture();
        var policy = CreateApprovedPolicy();
        await fixture.SaveAsync(policy);
        var version = policy.FindVersion(2)!;
        var subject = new CampaignSubject("policy", PolicyId, version.Identifier, version.Content.Title,
            version.Version, version.ContentSha256);
        await fixture.LaunchAsync(subject, audienceKind, audienceTeams ?? []);
        fixture.Subject = subject;
        fixture.Context = PolicyContext(await fixture.PolicyAsync());
        var acknowledged = await fixture.AcknowledgeAsync(Ada, new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero));
        Assert.True(acknowledged.IsSuccess, acknowledged.Error?.Message);
        return fixture;
    }

    static async Task<Fixture> TrainingCampaign()
    {
        var fixture = new Fixture();
        var first = new TrainingRequirementContent("Security Awareness", "Annual course",
            PolicyAudience.CoreSecurity, null, "manual");
        await TrainingSeed.DefineAsync(fixture.Provider, TenantId, ProgramId, "TR-SEC", first, Manager,
            new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var subject = new CampaignSubject("training", RequirementId, "TR-SEC", first.CourseName, 1,
            TrainingRequirementRules.Hash(TrainingRequirementRules.Clean(first)));
        await fixture.LaunchAsync(subject, PolicyAudience.CoreSecurity, []);
        fixture.Subject = subject;
        fixture.Context = new TypeIBaselineSourceReadContext(Uuid.Empty, []);
        var completed = await CampaignSeed.CompleteAsync(fixture.Provider, TenantId, ProgramId, CampaignId, Ada, 1,
            new DateOnly(2027, 3, 1), "manual", "certificate-a.pdf", Manager,
            new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero));
        Assert.True(completed.IsSuccess, completed.Error?.Message);
        return fixture;
    }

    static PolicyRules CreateApprovedPolicy()
    {
        var policy = new PolicyRules(TenantId, PolicyId);
        var createdAt = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.True(policy.Create(ProgramId, Uuid.CreateVersion4(), "POL-COMMS",
            PolicyContentValue("Access Control Policy v1"), Actor(AuthorId), AuthorId,
            createdAt).IsSuccess);
        Approve(policy, new DateOnly(2027, 1, 1), createdAt.AddMinutes(2));
        Assert.Null(policy.ProposeSuccessor(ProgramId, 1,
            PolicyContentValue("Access Control Policy v2"), Actor(AuthorId), AuthorId,
            new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero)));
        Approve(policy, new DateOnly(2027, 2, 1),
            new DateTimeOffset(2027, 1, 12, 12, 0, 0, TimeSpan.Zero), "impact-digest");
        return policy;
    }

    static void Approve(PolicyRules policy, DateOnly effectiveFrom, DateTimeOffset decidedAt,
        string? impactDigest = null)
    {
        var review = Uuid.CreateVersion4();
        Assert.Null(policy.Review(ProgramId, policy.Revision, review, "accept", "Reviewed",
            Actor(ReviewerId), ReviewerId, decidedAt.AddMinutes(-1)));
        Assert.Null(policy.Approve(ProgramId, policy.Revision, Uuid.CreateVersion4(), review,
            effectiveFrom, impactDigest is null, "Approved", impactDigest, Actor(ApproverId),
            ApproverId, decidedAt));
    }

    static PolicyContent PolicyContentValue(string title) => new(title, "Govern access",
        PolicyAudience.CoreSecurity, null, 12, "Review access quarterly.", null,
        "Security lead", []);

    static ActorReference Actor(Uuid memberId) => ActorReference.ForMember(memberId,
        memberId.ToString());

    /// <summary>Owners, projection fence and contributor composed over one in-memory store.</summary>
    sealed class Fixture : IAsyncDisposable
    {
        readonly InMemoryEventStore _events = new();
        public InMemoryEventStore Events => _events;

        public Fixture()
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(_events);
            services.AddSingleton<IDomainEventReader>(_events);
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(
                new PersistenceKvClient(new InMemoryKvClient())));
            services.AddPortia();
            services.AddVerifiedPolicyCampaignReader();
            Provider = services.BuildServiceProvider();
        }

        public ServiceProvider Provider { get; }

        public CampaignSubject Subject { get; set; } = null!;

        public TypeIBaselineSourceReadContext Context { get; set; } = null!;

        public ITypeIBaselineSourceContributor Contributor
        {
            get
            {
                var scope = Provider.CreateScope();
                var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
                var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
                var campaigns = new CampaignSource(reader, content, _events);
                var directory = new CampaignDirectory(campaigns, _events);
                return new PolicyCommunicationTypeIBaselineSourceContributor(directory, new PolicyReader(reader, _events, content), _events,
                    new CampaignDirectoryReadConsistency(directory, _events), campaigns, content);
            }
        }

        public async Task<PolicyReadSnapshot> PolicyAsync()
        {
            await using var scope = Provider.CreateAsyncScope();
            var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
            return await new PolicyReader(reader, _events, content).ReadAsync(TenantId, ProgramId, PolicyId);
        }

        public async Task SaveAsync(PolicyRules rules)
        {
            await using var scope = Provider.CreateAsyncScope();
            await PolicySeeds.AppendAsync(scope.ServiceProvider.GetRequiredService<IAggregateReader>(),
                scope.ServiceProvider.GetRequiredService<IAggregateWriter>(),
                scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), rules);
        }

        public async Task SaveAsync(Aggregate aggregate)
        {
            await using var scope = Provider.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAggregateWriter>().SaveAsync(aggregate,
                new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        }

        public Task<PolicyDistributionCampaign> LaunchAsync(CampaignSubject subject, string audienceKind, IReadOnlyList<string> teams)
        {
            var roster = new RosterAudience(new Dictionary<Uuid, RosterMatch>
            {
                [Ada] = new(Ada, "Ada", "employee", "Security", new DateOnly(2025, 1, 1)),
                [Bob] = new(Bob, "Bob", "employee", "Security", new DateOnly(2025, 1, 1)),
            }, new HashSet<Uuid> { Ada, Bob });
            return CampaignSeed.LaunchAsync(Provider, TenantId, ProgramId, CampaignId, subject, audienceKind, teams,
                RosterSnapshotId, new string('b', 64), roster, new DateOnly(2027, 4, 15),
                "Complete the required material", Manager, ManagerId, LaunchAt);
        }

        public Task<Result<ReceiverOutcome>> AcknowledgeAsync(Uuid person, DateTimeOffset at) =>
            CampaignSeed.AcknowledgeAsync(Provider, TenantId, ProgramId, CampaignId, person, Subject.Version,
                Subject.ContentSha256, Manager, Actor(person), true, at);

        public ValueTask DisposeAsync() => Provider.DisposeAsync();
    }

    sealed class CampaignDirectory(CampaignSource campaigns, InMemoryEventStore events) : ICampaignDirectoryReader
    {
        public async ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default)
        {
            var cursor = EventCursor.Start;
            await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString(),
                               "policy-distribution-campaigns"), cursor, ct))
                cursor = record.NextCursor;
            return new ProjectionCheckpoint(cursor);
        }

        public async ValueTask<Page<CampaignSummaryView>> ListProgramAsync(Uuid tenantId, Uuid programId, int limit,
            string? cursor, CancellationToken ct = default)
        {
            var state = (await campaigns.ReadAsync(TenantId, ProgramId, CampaignId, ct)).Value;
            var view = state.ToView(TypeIDate);
            var item = new CampaignSummaryView(TenantId, ProgramId, CampaignId, view.Subject.Kind,
                view.Subject.RecordId, view.Subject.Identifier, view.Subject.Version, view.Subject.Title, view.DueOn,
                view.Status == "closed" ? "closed" : "open", view.Totals.LaunchAudience, view.LaunchedAt);
            return new Page<CampaignSummaryView>([item], null);
        }

        public ValueTask<IReadOnlyList<Uuid>> ListForSubjectAsync(Uuid tenantId, Uuid programId, Uuid subjectId,
            long version, CancellationToken ct = default) => ValueTask.FromResult<IReadOnlyList<Uuid>>([]);
    }
}

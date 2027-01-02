using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Projections;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Contracts;
using Badger.Features.Commitments.Readers;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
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
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Commands;
using Badger.Features.Commitments.Events;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Queries;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
namespace Badger.Tests.Features.Commitments.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalCommitmentDecisionTransportTests
{
    [Fact]
    public async Task ShouldReplayOriginalRetirementGivenSameCommandAndLaterServerClock()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(approval: true);
        Assert.True((await fixture.DecideAsync(approval: true, "http")).IsSuccess);
        var commandId = Uuid.CreateVersion4();
        var request = new RetireCommitment(Uuid.CreateVersion4(), fixture.Tenant, fixture.Program, fixture.DraftId, 1,
            new DateOnly(2027, 1, 1), "The original accepted retirement.");
        var first = await IdentifiedRetirementAsync(fixture.Provider, fixture.Approver, request, commandId);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var accepted = await fixture.ReadAsync();
        fixture.Clock.Now = fixture.Clock.Now.AddMinutes(1);

        // Act
        var replay = await IdentifiedRetirementAsync(fixture.Provider, fixture.Approver, request, commandId);
        var retained = await fixture.ReadAsync();

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(accepted.SourcePhysicalPosition, retained.SourcePhysicalPosition);
        Assert.Equal(accepted.RetiredEffectiveOn, retained.RetiredEffectiveOn);
        Assert.Equal(accepted.RetirementRationale, retained.RetirementRationale);
    }

    static async Task<Result> IdentifiedRetirementAsync(IServiceProvider provider, Uuid user, RetireCommitment request, Uuid commandId)
    {
        request = request with { CommandId = commandId };
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            new RequestDispatchContext(ProgramManagementServices.Actor(user),
                new HttpInvocation("POST", "/synthetic/commitment/retirement", "/synthetic/commitment/retirement", "synthetic"),
                new RequestMetadata(commandId, commandId)), CancellationToken.None);
    }

    [Theory]
    [InlineData(false, "direct")]
    [InlineData(false, "mcp")]
    [InlineData(true, "direct")]
    [InlineData(true, "mcp")]
    public async Task ShouldRefusePersonalCommitmentDecisionGivenNonHttpInvocation(bool approval, string transport)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(approval);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(approval, transport);
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal(before.AcceptedReviewDecisionId, after.AcceptedReviewDecisionId);
        Assert.Equal(before.EffectiveVersionCount, after.EffectiveVersionCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRetainAttributedCommitmentDecisionGivenNativeHttp(bool approval)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(approval);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(approval, "http");
        var after = await fixture.ReadAsync();

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition + 1, after.SourcePhysicalPosition);
        var events = await fixture.ReadEventsAsync();
        Assert.Equal(approval ? 1 : 0, after.EffectiveVersionCount);
        if (approval)
        {
            var decision = Assert.IsType<CommitmentApproved>(events[^1]);
            Assert.Equal(RbacIds.Member(fixture.Tenant, fixture.Approver).ToString(), decision.Actor.Id);
            Assert.Equal(fixture.ReviewId, decision.AcceptedReviewDecisionId);
        }
        else
        {
            var decision = Assert.IsType<CommitmentReviewed>(events[^1]);
            Assert.Equal(RbacIds.Member(fixture.Tenant, fixture.Reviewer).ToString(), decision.Actor.Id);
            Assert.Equal("verified", decision.SourceVerification);
            Assert.Equal("MSA 4.1", Assert.IsType<CommitmentReviewedContent>(Assert.Single((await fixture.ReadChangeAsync(decision)).Changes)).SourceVerifiedReference);
            Assert.Null(decision.Version);
        }
    }

    [Theory]
    [InlineData(false, "author", "A commitment author cannot review a revision they authored.")]
    [InlineData(true, "author", "A commitment author cannot approve a revision they authored.")]
    [InlineData(true, "reviewer", "The accepted reviewer cannot also approve the same revision.")]
    public async Task ShouldPreserveCommitmentSeparationGivenNativeHttpConflictingActor(bool approval, string actor, string message)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(approval);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(approval, "http", actor == "author" ? fixture.Author : fixture.Reviewer);
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(message, result.Error!.Message);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldPreserveAssignedParticipantGivenNativeHttpUnassignedManager(bool approval)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(approval, assigned: true);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(approval, "http", fixture.Other);
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(approval ? "Only an assigned approver of this exact revision can approve it." :
            "Only an assigned reviewer of this exact revision can review it.", result.Error!.Message);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
    }

    [Theory]
    [InlineData("direct")]
    [InlineData("mcp")]
    public async Task ShouldRefusePersonalCommitmentRetirementGivenNonHttpInvocation(string transport)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(approval: true);
        var approval = await fixture.DecideAsync(approval: true, "http");
        Assert.True(approval.IsSuccess, approval.Error?.Message);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.RetireAsync(transport);
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
        Assert.False(after.IsRetired);
    }

    [Fact]
    public async Task ShouldApproveAfterNamingEveryDependentGivenProgramWithMoreThanTwoThousandBoundaries()
    {
        // Arrange
        var boundaries = new LargeProgramBoundaryDirectory(2_201);
        await using var fixture = await Fixture.CreateAsync(approval: true, boundaries: boundaries);
        boundaries.CommitmentId = fixture.DraftId;
        await using var scope = fixture.Provider.CreateAsyncScope();

        // Act
        var preview = await scope.ServiceProvider.GetRequiredService<CommitmentImpactService>().PreviewAsync(
            new PreviewCommitmentImpact(fixture.Tenant, fixture.Program, fixture.DraftId, 1),
            TestContext.Current.CancellationToken);
        var approved = await fixture.DecideAsync(approval: true, "http");
        var after = await fixture.ReadAsync();

        // Assert
        Assert.True(preview.IsSuccess, preview.Error?.Message);
        var dependent = Assert.Single(preview.Value.Dependents);
        Assert.Equal(boundaries.LastBoundaryId, dependent.RecordId);
        Assert.Equal("approved_scope_entry", dependent.Relationship);
        Assert.True(approved.IsSuccess, approved.Error?.Message);
        Assert.Equal(1, after.EffectiveVersionCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReplayOneCommitmentDecisionGivenSameCommandAndOriginalRevision(bool approval)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(approval);
        var commandId = Uuid.CreateVersion4();
        var digest = "unused";
        if (approval)
        {
            await using var scope = fixture.Provider.CreateAsyncScope();
            var preview = await scope.ServiceProvider.GetRequiredService<CommitmentImpactService>()
                .PreviewAsync(new PreviewCommitmentImpact(fixture.Tenant, fixture.Program, fixture.DraftId, 1),
                    CancellationToken.None);
            Assert.True(preview.IsSuccess, preview.Error?.Message);
            digest = preview.Value.Digest;
        }
        IRequest request = approval
            ? new ApproveCommitmentDraft(commandId, fixture.Tenant, fixture.Program, fixture.DraftId,
                1, fixture.ReviewId, new DateOnly(2026, 9, 1), "Approved", digest)
            : new ReviewCommitmentDraft(commandId, fixture.Tenant, fixture.Program, fixture.DraftId,
                1, "accept", "Reviewed", "Security owner", "applicable", "supported",
                SourceVerifiedReference: "MSA 4.1", SourceEvidence: "Signed MSA section 4.1");
        var user = approval ? fixture.Approver : fixture.Reviewer;
        await HttpAsync(fixture.Provider, user, request);
        var before = await fixture.ReadAsync();
        IRequest changed = request switch
        {
            ApproveCommitmentDraft command => command with { ExpectedRevision = 2 },
            ReviewCommitmentDraft command => command with { Rationale = "Changed" },
            _ => throw new InvalidOperationException(),
        };

        // Act
        await HttpAsync(fixture.Provider, user, request);
        await HttpAsync(fixture.Provider, user, changed, RequestErrorKind.Conflict);
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
        Assert.Equal(before.EffectiveVersionCount, after.EffectiveVersionCount);
    }

    [Fact]
    public async Task ShouldRetainAttributedCommitmentRetirementGivenNativeHttp()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(approval: true);
        var approval = await fixture.DecideAsync(approval: true, "http");
        Assert.True(approval.IsSuccess, approval.Error?.Message);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.RetireAsync("http");
        var after = await fixture.ReadAsync();
        var events = await fixture.ReadEventsAsync();

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition + 1, after.SourcePhysicalPosition);
        Assert.True(after.IsRetired);
        Assert.Equal(new DateOnly(2027, 1, 1), after.RetiredEffectiveOn);
        var retired = Assert.IsType<CommitmentRetired>(events[^1]);
        Assert.Equal(RbacIds.Member(fixture.Tenant, fixture.Approver).ToString(), retired.Actor.Id);
        Assert.Equal("The service commitment was superseded by the current engagement terms.", Assert.IsType<CommitmentRetiredContent>(Assert.Single((await fixture.ReadChangeAsync(retired)).Changes)).Rationale);
    }

    internal static async Task HttpAsync(IServiceProvider provider, Uuid user, IRequest request,
        RequestErrorKind? expectedFailure = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            Context(user, "http"), CancellationToken.None);
        if (expectedFailure is { } error)
            Assert.Equal(error, result.Error?.Kind);
        else
            Assert.True(result.IsSuccess, result.Error?.Message);
    }

    static RequestDispatchContext Context(Uuid user, string transport) => new(ProgramManagementServices.Actor(user),
        transport == "http" ? new HttpInvocation("POST", "/synthetic/commitment/decision", "/synthetic/commitment/decision", "synthetic") :
        transport == "mcp" ? new McpInvocation("synthetic.commitment.decision") : new DirectInvocation());

    sealed class Fixture : IAsyncDisposable
    {
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid DraftId => CommitmentDraft.IdFor(Tenant, Program, "service_commitment", "SC-TRANSPORT");
        public Uuid Author { get; } = Uuid.CreateVersion4();
        public Uuid Reviewer { get; } = Uuid.CreateVersion4();
        public Uuid Approver { get; } = Uuid.CreateVersion4();
        public Uuid Other { get; } = Uuid.CreateVersion4();
        public Uuid ReviewId { get; } = Uuid.CreateVersion4();
        readonly CassieRepositoryTestDatabase _database;
        readonly ServiceProvider _provider;
        public ServiceProvider Provider => _provider;
        public FixtureClock Clock { get; } = new();
        readonly FitzCommitmentDraftDirectory _directory;
        readonly AsyncServiceScope _directoryScope;
        static readonly DateTimeOffset At = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

        Fixture(CassieRepositoryTestDatabase database, IBoundaryDirectoryReader? boundaries)
        {
            _database = database;
            var services = new ServiceCollection();
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = database.ConnectionString
            }).Build(), developerAuthentication: true);
            var events = new InMemoryEventStore();
            var client = new InMemoryKvClient();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddSingleton<IKvClient>(client);
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(
                new RecordingPermissionAuthorizer(allowed: true)));
            services.AddSingleton<ITenantActivity, ActiveTenant>();
            services.AddSingleton<ITenantMembershipDirectoryReader, AlwaysMemberDirectory>();
            services.AddSingleton<TimeProvider>(Clock);
            if (boundaries is not null)
                services.AddSingleton(boundaries);
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _directoryScope = _provider.CreateAsyncScope();
            _directory = _directoryScope.ServiceProvider.GetRequiredService<FitzCommitmentDraftDirectory>();
        }

        public static async Task<Fixture> CreateAsync(bool approval, bool assigned = false,
            IBoundaryDirectoryReader? boundaries = null)
        {
            var database = await CassieRepositoryTestDatabase.OpenAsync(
                [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements]);
            Fixture fixture;
            try
            {
                fixture = new Fixture(database, boundaries);
            }
            catch
            {
                await database.DisposeAsync();
                throw;
            }
            await ProgramManagementServices.SeedAsync(fixture._provider, new ProgramRules(fixture.Tenant, fixture.Program), program =>
            {
                Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                    fixture.Author, "Client manager", At));
                return Result.Success;
            });
            await ProgramManagementServices.SeedAsync(fixture._provider, new CommitmentRules(fixture.Tenant, fixture.DraftId), draft =>
            {
                Assert.True(draft.Create(fixture.Program, Uuid.CreateVersion4(), Uuid.CreateVersion4(),
                    "service_commitment", "SC-TRANSPORT", "Protect customer data", "Contractual commitment", "MSA 4.1",
                    fixture.Member(fixture.Author), "Author", At).IsSuccess);
                if (assigned)
                    Assert.Null(draft.AssignResponsibility(new ResponsibilityScope("commitment", draft.Id, draft.Id, draft.Revision),
                        Uuid.CreateVersion4(), fixture.Member(approval ? fixture.Approver : fixture.Reviewer),
                        approval ? ResponsibilityType.PolicyApprover : ResponsibilityType.AssignedReviewer,
                        fixture.Member(fixture.Author), "Author", At, At, null, []));
                if (approval)
                    Assert.Null(draft.Review(fixture.Program, draft.Revision, fixture.ReviewId, "accept", "Security owner",
                        "applicable", "supported", null, "Verified source", fixture.Member(fixture.Reviewer), "Reviewer",
                        At.AddMinutes(1), sourceVerifiedReference: "MSA 4.1", sourceEvidence: "Signed MSA section 4.1"));
                return Result.Success;
            });
            var pattern = EventStreamPattern.ForPattern(fixture.Tenant.ToString(), "commitment-drafts");
            await using var batch = await fixture._directory.BeginAsync(new ProjectionBatchContext(
                new CheckpointIdentity(FitzCommitmentDraftDirectory.ProjectorName, pattern), ProjectionCheckpoint.Start));
            var cursor = EventCursor.Start;
            await foreach (var record in fixture._provider.GetRequiredService<IDomainEventReader>().ReadAsync(pattern, cursor, CancellationToken.None))
            {
                await fixture._directory.ApplyAsync(record.Event);
                cursor = record.NextCursor;
            }
            await batch.CommitAsync(new ProjectionCheckpoint(cursor));
            return fixture;
        }

        Uuid Member(Uuid user) => RbacIds.Member(Tenant, user);
        public Task<CommitmentRules> ReadAsync() => ProgramManagementServices.HydrateAsync(_provider, new CommitmentRules(Tenant, DraftId));
        public async Task<CommitmentMutationContent> ReadChangeAsync(ICommitmentFact fact)
        {
            await using var scope = _provider.CreateAsyncScope();
            return await CommitmentFactContent.ReadChangeAsync(scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), fact);
        }
        public async Task<IReadOnlyList<DomainEvent>> ReadEventsAsync()
        {
            var events = new List<DomainEvent>();
            await foreach (var record in _provider.GetRequiredService<IDomainEventReader>().ReadAsync(
                EventStreamPattern.ForPattern(Tenant.ToString(), "commitment-drafts"), EventCursor.Start, CancellationToken.None))
                events.Add(record.Event);
            return events;
        }
        public async Task<Result> DecideAsync(bool approval, string transport, Uuid? user = null)
        {
            var draft = await ReadAsync();
            await using var scope = _provider.CreateAsyncScope();
            var services = scope.ServiceProvider;
            IRequest request;
            if (approval)
            {
                var impact = await services.GetRequiredService<CommitmentImpactService>().PreviewAsync(
                    new PreviewCommitmentImpact(Tenant, Program, DraftId, draft.Revision), CancellationToken.None);
                Assert.True(impact.IsSuccess, impact.Error?.Message);
                request = new ApproveCommitmentDraft(Uuid.CreateVersion4(), Tenant, Program, DraftId, draft.Revision, ReviewId,
                    new DateOnly(2026, 9, 1), "Approved independently", impact.Value.Digest);
            }
            else
                request = new ReviewCommitmentDraft(Uuid.CreateVersion4(), Tenant, Program, DraftId, draft.Revision, "accept", "Reviewed independently",
                    "Security owner", "applicable", "supported", SourceVerifiedReference: "MSA 4.1", SourceEvidence: "Signed MSA section 4.1");
            return await services.GetRequiredService<IRequestBus>().DispatchAsync(request,
                Context(user ?? (approval ? Approver : Reviewer), transport), CancellationToken.None);
        }

        public async Task<Result> RetireAsync(string transport)
        {
            var draft = await ReadAsync();
            await using var scope = _provider.CreateAsyncScope();
            var request = new RetireCommitment(Uuid.CreateVersion4(), Tenant, Program, DraftId, draft.Revision,
                new DateOnly(2027, 1, 1),
                "The service commitment was superseded by the current engagement terms.");
            return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
                Context(Approver, transport), CancellationToken.None);
        }
        public sealed class FixtureClock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 9, 1, 13, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await _directoryScope.DisposeAsync();
                await _provider.DisposeAsync();
            }
            finally
            {
                await _database.DisposeAsync();
            }
        }
    }
}

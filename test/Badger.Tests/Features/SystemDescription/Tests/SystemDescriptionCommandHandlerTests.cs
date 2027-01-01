using Cntryl.Fitz.Testing;
using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Artifacts.Persistence;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Processes;
using Badger.Features.SystemDescription.Rules;
using Badger.Features.SystemDescription.Services;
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
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
using Badger.Features.SystemDescription.Handlers;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Readers;
using Badger.Features.Work.Authorizers;
using Badger.Tests;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.SystemDescription.Tests;

public sealed class SystemDescriptionCommandHandlerTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 17, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldReviewApproveBindAndExportExactVersionGivenIndependentActors()
    {
        // Arrange
        await using var fixture = new Fixture();
        var descriptionId = await fixture.SeedDescriptionAsync(typeII: false);

        // Act
        var review = await fixture.ReviewHandler().HandleAsync(Fixture.Context(
            fixture.ReviewerId, new ReviewSystemDescription(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                descriptionId, 1, "approve", "Required sections and current sources reviewed.", 1)),
            CancellationToken.None);
        var approval = await fixture.ApproveHandler().HandleAsync(Fixture.Context(
            fixture.ApproverId, new ApproveSystemDescription(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                descriptionId, 1, "Management approves the current system description.", 2)),
            CancellationToken.None);
        var binding = await fixture.BindHandler().HandleAsync(Fixture.Context(fixture.ApproverId,
            new BindSystemDescriptionToExamination(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                descriptionId, 1, fixture.ExaminationId, "type_i_baseline", 3)), CancellationToken.None);
        var export = await fixture.ExportHandler().HandleAsync(Fixture.Context(fixture.ApproverId,
            new GenerateSystemDescriptionExport(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                descriptionId, 1, "pdf", "type-i-description-v1")), CancellationToken.None);
        var saved = await fixture.Descriptions.ReadAsync(fixture.TenantId,
            fixture.ProgramId, descriptionId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(review.IsSuccess, review.Error?.Message);
        Assert.True(approval.IsSuccess, approval.Error?.Message);
        Assert.True(binding.IsSuccess, binding.Error?.Message);
        Assert.True(export.IsSuccess, export.Error?.Message);
        Assert.Equal("approved", saved.CurrentVersion!.Status);
        Assert.Equal("type_i_baseline", Assert.Single(saved.Read().Bindings).Purpose);
        Assert.Equal(4, saved.Revision);
        var state = await fixture.ExportProcesses.ReadAsync(fixture.TenantId, SystemDescriptionExportProcess.IdFor(descriptionId, 1, "type-i-description-v1"), Uuid.Empty, CancellationToken.None);
        var output = await fixture.Content.ReadJsonAsync<SystemDescriptionExportOutput>(fixture.TenantId.ToString(),
            state!.Output!, TestContext.Current.CancellationToken);
        Assert.Equal("pdf", output.Format);
        Assert.True(output.Artifact.Length > 0);
    }

    [Fact]
    public async Task ShouldRejectAuthorApprovalGivenReviewedSystemDescription()
    {
        // Arrange
        await using var fixture = new Fixture();
        var descriptionId = await fixture.SeedDescriptionAsync(typeII: false);
        var review = await fixture.ReviewHandler().HandleAsync(Fixture.Context(fixture.ReviewerId,
            new ReviewSystemDescription(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, descriptionId,
                1, "approve", "Independent review complete.", 1)), CancellationToken.None);
        Assert.True(review.IsSuccess, review.Error?.Message);

        // Act
        var result = await fixture.ApproveHandler().HandleAsync(Fixture.Context(fixture.UserId,
            new ApproveSystemDescription(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, descriptionId,
                1, "Author cannot approve their own description.", 2)), CancellationToken.None);
        var saved = await fixture.Descriptions.ReadAsync(fixture.TenantId,
            fixture.ProgramId, descriptionId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(saved.Read().Approvals);
        Assert.Equal(2, saved.Revision);
    }

    [Fact]
    public async Task ShouldRecordNonMaterialPeriodChangeDecisionGivenCurrentTypeIIDraft()
    {
        // Arrange
        await using var fixture = new Fixture();
        var changeId = Uuid.CreateVersion4();
        var descriptionId = await fixture.SeedDescriptionAsync(typeII: true, changeId);

        // Act
        var result = await fixture.NoChangeHandler().HandleAsync(Fixture.Context(fixture.ReviewerId,
            new RecordSystemDescriptionNoChangeDecision(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                descriptionId, 1, changeId, "The reviewed change does not alter the described system.", 1)),
            CancellationToken.None);
        var saved = await fixture.Descriptions.ReadAsync(fixture.TenantId,
            fixture.ProgramId, descriptionId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(changeId, Assert.Single(saved.Read().NoChangeDecisions).ChangeId);
        Assert.Equal(2, saved.Revision);
    }

    [Fact]
    public async Task ShouldProposeSuccessorFromApprovedVersionGivenChangeReason()
    {
        // Arrange
        await using var fixture = new Fixture();
        var descriptionId = await fixture.SeedApprovedDescriptionAsync();

        // Act
        var result = await fixture.ProposeSuccessorHandler().HandleAsync(Fixture.Context(
            fixture.UserId, new ProposeSystemDescriptionSuccessor(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, descriptionId, 3, "Reflect the approved service expansion.")),
            CancellationToken.None);
        var saved = await fixture.Descriptions.ReadAsync(
            fixture.TenantId, fixture.ProgramId, descriptionId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("approved", saved.FindVersion(1)!.Status);
        Assert.Equal("draft", saved.CurrentVersion!.Status);
        Assert.Equal(2, saved.CurrentVersion.Version);
        Assert.Equal("Reflect the approved service expansion.", saved.CurrentVersion.ChangeReason);
        Assert.Equal("The Sample System", saved.CurrentVersion.Content.Title);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly TimeProvider _clock = new FixedTimeProvider(Now.AddMinutes(3));
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ProgramId { get; } = Uuid.CreateVersion4();
        public Uuid ExaminationId { get; } = Uuid.CreateVersion4();
        public Uuid BaselineId { get; } = Uuid.CreateVersion4();
        public Uuid PeriodId { get; } = Uuid.CreateVersion4();
        public Uuid CloseSnapshotId { get; } = Uuid.CreateVersion4();
        public Uuid UserId { get; } = Uuid.CreateVersion4();
        public Uuid ReviewerId { get; } = Uuid.CreateVersion4();
        public Uuid ApproverId { get; } = Uuid.CreateVersion4();
        public InMemoryEventStore Events { get; } = new();
        public IImmutableContentStore Content { get; } = DescriptionSeeds.Content();
        public FitzKvSystemDescriptionExportProcesses ExportProcesses { get; } = new FitzKvSystemDescriptionExportProcesses(new InMemoryKvClient());
        public SystemDescriptionReader Descriptions => new(Reader, Events, Content);
        public SystemDescriptionOperations Operations => new(new NativeOperationExecutor(Reader, Executor, Content), Descriptions, Content, _clock);
        public IAggregateReader Reader { get; }
        public IAggregateWriter Writer { get; }
        public IAggregateExecutor Executor { get; }

        public Fixture()
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(Events);
            services.AddPortia();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
            Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        }

        public ReviewSystemDescriptionHandler ReviewHandler() => new(Operations);
        public ApproveSystemDescriptionHandler ApproveHandler() => new(Operations);
        public RecordSystemDescriptionNoChangeDecisionHandler NoChangeHandler() => new(Operations);
        public BindSystemDescriptionToExaminationHandler BindHandler() => new(Operations);
        readonly string _artifactDirectory = Path.Combine(Path.GetTempPath(), "bdgrz-description-command-" + Guid.NewGuid().ToString("N"));
        public GenerateSystemDescriptionExportHandler ExportHandler() => new(new SystemDescriptionExportProcess(ExportProcesses, Descriptions, Content,
            new Badger.Features.Artifacts.Persistence.LocalArtifactContentStore(new Badger.Features.Artifacts.Persistence.ArtifactContentStoreOptions(_artifactDirectory, new byte[32],
                Badger.Features.Artifacts.Services.ArtifactContentLimits.MaxContentLength), _clock), _clock));
        public ProposeSystemDescriptionSuccessorHandler ProposeSuccessorHandler() =>
            new(Operations);

        public static Cntryl.Portia.RequestContext<T> Context<T>(Uuid userId, T request)
            where T : IRequestBase => new(request, new RequestDispatchContext(Actor(userId),
            new HttpInvocation("POST", "/api/v1/system-descriptions",
                "/api/v1/system-descriptions", "system-description-test")));

        public async Task<Uuid> SeedDescriptionAsync(bool typeII, Uuid changeId = default)
        {
            var descriptionId = Uuid.CreateVersion4();
            var content = DraftContent(changeId);
            var scope = typeII
                ? new SystemDescriptionScope("type_ii", ExaminationId, BaselineId, PeriodId,
                    CloseSnapshotId)
                : new SystemDescriptionScope("type_i", ExaminationId, BaselineId, null, null);
            var aggregate = new Badger.Features.SystemDescription.Rules.SystemDescriptionRules(
                TenantId, ProgramId, descriptionId);
            Assert.Null(aggregate.Create(Uuid.CreateVersion4(), scope, content,
                RbacIds.Member(TenantId, UserId), "author@example.test", Now));
            await DescriptionSeeds.WriteAsync(Writer, Content, aggregate);
            return descriptionId;
        }

        public async Task<Uuid> SeedApprovedDescriptionAsync()
        {
            var descriptionId = Uuid.CreateVersion4();
            var aggregate = new Badger.Features.SystemDescription.Rules.SystemDescriptionRules(
                TenantId, ProgramId, descriptionId);
            Assert.Null(aggregate.Create(Uuid.CreateVersion4(), new SystemDescriptionScope("type_i",
                    ExaminationId, BaselineId, null, null), DraftContent(Uuid.Empty),
                RbacIds.Member(TenantId, UserId), "author@example.test", Now));
            Assert.Null(aggregate.Review(1, RbacIds.Member(TenantId, ReviewerId),
                "reviewer@example.test", "approve", "Reviewed exact draft.", Now.AddMinutes(1)));
            Assert.Null(aggregate.Approve(1, RbacIds.Member(TenantId, ApproverId),
                "approver@example.test", "Management approved the exact version.",
                Now.AddMinutes(2)));
            await DescriptionSeeds.WriteAsync(Writer, Content, aggregate);
            return descriptionId;
        }

        static SystemDescriptionDraftContent DraftContent(Uuid changeId) =>
            new("The Sample System", [
                Section("services"),
                Section("commitments_requirements"),
                Section("components_infrastructure_software"),
                Section("people"),
                Section("procedures"),
                Section("information_data_flows"),
                Section("system_boundary"),
                Section("control_environment"),
                Section("user_entity_controls"),
                Section("subservice_organizations"),
                Section("exclusions"),
                Section("relevant_changes"),
            ], [], changeId == Uuid.Empty ? [] : [new SystemDescriptionPeriodChange(changeId,
                false, new string('a', 64))], []);

        static SystemDescriptionSection Section(string id) =>
            new(id, id.Replace('_', ' '), "Current system fact.", "complete", null);

        static ClaimsPrincipal Actor(Uuid userId) => new(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString()),
                new Claim("email", "system-description@example.test")], "BdgrzSession"));

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
            if (Directory.Exists(_artifactDirectory))
                Directory.Delete(_artifactDirectory, recursive: true);
        }
    }

    sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

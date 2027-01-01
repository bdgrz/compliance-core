using Badger.Tests.Testing;
using Badger.Features.Boundaries.Projections;
using Badger.Features.Programs.Projections;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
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
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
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
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Boundaries.Events;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Incidents.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
namespace Badger.Tests.Features.Boundaries.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalBoundaryDecisionTransportTests
{
    [Theory]
    [InlineData("review", "direct")]
    [InlineData("review", "mcp")]
    [InlineData("approval", "direct")]
    [InlineData("approval", "mcp")]
    [InlineData("review", "http")]
    [InlineData("approval", "http")]
    public async Task ShouldRequirePersonalSubmissionGivenValidBoundaryDecision(string action, string transport)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, transport);
        var after = await fixture.ReadAsync();

        // Assert
        if (transport == "http")
        {
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal(before.SourcePhysicalPosition + 1, after.SourcePhysicalPosition);
            await fixture.AssertAttributionAsync(action);
        }
        else
        {
            Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
            Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
            Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
        }
    }

    [Theory]
    [InlineData("review", "author", RequestErrorKind.Forbidden, "A boundary author cannot review their own draft.")]
    [InlineData("approval", "author", RequestErrorKind.Forbidden, "A boundary author cannot approve their own draft.")]
    [InlineData("review", "stale", RequestErrorKind.Conflict, "The boundary draft changed. Reload it before review.")]
    [InlineData("approval", "stale", RequestErrorKind.Conflict, "The boundary draft changed or its projection has not reached the requested revision.")]
    [InlineData("approval", "review", RequestErrorKind.Conflict, "Approval requires the latest accepted review of this draft revision.")]
    [InlineData("approval", "digest", RequestErrorKind.Conflict, "The impact preview changed. Reload it before approval.")]
    public async Task ShouldPreserveSourceRefusalGivenNativeHttpBoundaryDecision(string action, string fault, RequestErrorKind kind, string message)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, "http", fault == "author", fault == "stale", fault == "review", fault == "digest");

        // Assert
        Assert.Equal(kind, result.Error?.Kind);
        Assert.Equal(message, result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition, (await fixture.ReadAsync()).SourcePhysicalPosition);
    }

    [Theory]
    [InlineData("review")]
    [InlineData("approval")]
    public async Task ShouldReturnOriginalDecisionGivenExactPersonalHttpRetry(string action)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var first = await fixture.DecideAsync(action, "http");
        Assert.True(first.IsSuccess, first.Error?.Message);
        var accepted = await fixture.ReadAsync();

        // Act
        var retry = await fixture.DecideAsync(action, "http");
        var retained = await fixture.ReadAsync();

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(accepted.SourcePhysicalPosition, retained.SourcePhysicalPosition);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly CassieRepositoryTestDatabase _database;
        readonly Uuid _tenant = Uuid.CreateVersion4();
        readonly Uuid _program = Uuid.CreateVersion4();
        readonly Uuid _author = Uuid.CreateVersion4();
        readonly Uuid _reviewer = Uuid.CreateVersion4();
        readonly Uuid _approver = Uuid.CreateVersion4();
        readonly Uuid _boundary = Uuid.CreateVersion4();
        readonly Uuid _version;
        readonly Uuid _review = Uuid.CreateVersion4();
        readonly Uuid _approval = Uuid.CreateVersion4();
        string _digest = string.Empty;

        Fixture(CassieRepositoryTestDatabase database)
        {
            _database = database;
            _version = Uuid.CreateVersion5(_boundary, "draft-1");
            var services = new ServiceCollection();
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = database.ConnectionString
            }).Build(), developerAuthentication: true);
            var events = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(new RecordingPermissionAuthorizer(true)));
            services.AddSingleton<ITenantActivity, ActiveTenant>();
            services.AddSingleton<ITenantMembershipDirectoryReader, AlwaysMemberDirectory>();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        }

        public static async Task<Fixture> CreateAsync(string action)
        {
            var database = await CassieRepositoryTestDatabase.OpenAsync(
                [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements]);
            Fixture fixture;
            try
            {
                fixture = new Fixture(database);
            }
            catch
            {
                await database.DisposeAsync();
                throw;
            }
            try
            {
                var now = DateTimeOffset.UtcNow;
                var author = RbacIds.Member(fixture._tenant, fixture._author);
                await ProgramManagementServices.SeedAsync(fixture._provider, new ProgramRules(fixture._tenant, fixture._program), program =>
                {
                    Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null), author, "Author", now));
                    return Result.Success;
                });
                await ProgramManagementServices.SeedAsync(fixture._provider, new BoundaryRules(fixture._tenant, fixture._boundary), boundary =>
                    boundary.Create(fixture._program, fixture._version, new BoundaryContent("Service scope", "readiness", ["security"], []), author, "Author", now));
                if (action == "approval")
                {
                    Assert.True((await fixture.DecideAsync("review", "http")).IsSuccess);
                    await using var scope = fixture._provider.CreateAsyncScope();
                    var directory = (CassieBoundaryDirectory)scope.ServiceProvider.GetRequiredService<IBoundaryDirectoryProjection>();
                    var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName, EventStreamPattern.ForPattern(fixture._tenant.ToString()));
                    await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start)))
                    {
                        await foreach (var record in fixture._provider.GetRequiredService<IDomainEventReader>().ReadAsync(EventStreamPattern.ForPattern(fixture._tenant.ToString()), EventCursor.Start, CancellationToken.None))
                            await directory.ApplyAsync(record.Event);
                        await batch.CommitAsync(ProjectionCheckpoint.Start);
                    }
                    var preview = await scope.ServiceProvider.GetRequiredService<BoundaryImpactService>().PreviewAsync(new PreviewBoundaryImpact(fixture._tenant, fixture._boundary, fixture._version, 1), CancellationToken.None);
                    Assert.True(preview.IsSuccess, preview.Error?.Message);
                    Assert.True(preview.Value.Complete);
                    fixture._digest = preview.Value.Digest;
                }
                return fixture;
            }
            catch
            {
                await fixture.DisposeAsync();
                throw;
            }
        }

        public async Task<Result> DecideAsync(string action, string transport, bool author = false, bool stale = false, bool wrongReview = false, bool wrongDigest = false)
        {
            IRequest request = action == "review" ? new ReviewBoundary(_review, _tenant, _boundary, _version, stale ? 2 : 1, "accept", "Independent review") :
                new ApproveBoundary(_approval, _tenant, _boundary, _version, stale ? 2 : 1, wrongReview ? Uuid.CreateVersion4() : _review, new DateOnly(2026, 10, 1), "Approved", wrongDigest ? "STALE" : _digest);
            RequestInvocation invocation = transport == "http" ? new HttpInvocation("POST", "/synthetic/boundary/decision", "/synthetic/boundary/decision", "synthetic") :
                transport == "mcp" ? new McpInvocation("synthetic.boundary.decision") : new DirectInvocation();
            await using var scope = _provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
                new RequestDispatchContext(ProgramManagementServices.Actor(author ? _author : action == "review" ? _reviewer : _approver), invocation,
                    new RequestMetadata(action == "review" ? _review : _approval, _review, null)), CancellationToken.None);
        }

        public async Task AssertAttributionAsync(string action)
        {
            DomainEvent? last = null;
            await foreach (var record in _provider.GetRequiredService<IDomainEventReader>().ReadAsync(EventStreamPattern.ForPattern(_tenant.ToString()), EventCursor.Start, CancellationToken.None))
                if (record.Event is BoundaryReviewed or BoundaryApproved)
                    last = record.Event;
            if (action == "review")
            {
                var review = Assert.IsType<BoundaryReviewed>(last);
                Assert.Equal(RbacIds.Member(_tenant, _reviewer).ToString(), review.Actor.Id);
                Assert.Equal(_version, review.DraftVersionId);
                Assert.Equal(1, review.Revision);
                Assert.Equal(_review, review.DecisionId);
            }
            else
            {
                var approval = Assert.IsType<BoundaryApproved>(last);
                Assert.Equal(RbacIds.Member(_tenant, _approver).ToString(), approval.Actor.Id);
                Assert.Equal(_version, approval.DraftVersionId);
                Assert.Equal(1, approval.Revision);
                Assert.Equal(_review, approval.AcceptedReviewDecisionId);
                var change = await BoundaryFactContent.ReadChangeAsync(_provider.GetRequiredService<Badger.Features.Content.Contracts.IImmutableContentStore>(), approval);
                Assert.Equal(_digest, Assert.IsType<BoundaryApprovedContent>(Assert.Single(change.Changes)).ImpactDigest);
                Assert.True((await ReadAsync()).IsVersionApproved(_version));
            }
        }

        public Task<BoundaryRules> ReadAsync() => ProgramManagementServices.HydrateAsync(_provider, new BoundaryRules(_tenant, _boundary));
        public async ValueTask DisposeAsync()
        {
            try
            {
                await _provider.DisposeAsync();
            }
            finally
            {
                await _database.DisposeAsync();
            }
        }
    }
}

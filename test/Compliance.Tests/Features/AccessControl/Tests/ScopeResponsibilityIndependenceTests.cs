using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Processes;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Rules;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Responsibilities.Readers;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Contracts;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.AdvisorCollaboration.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPopulations.Tests;
using Bdgrz.Compliance.Tests.Features.AuditorRequests.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Criteria.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.Independence.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Retention.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.Snapshots.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.SourceUse.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.TechnologyInventory.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Tests.Features.Workforce.Tests;
using Bdgrz.Compliance;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Authorizers;
using Bdgrz.Compliance.Features.Boundaries.Models;
using Bdgrz.Compliance.Features.Boundaries.Projections;
using Bdgrz.Compliance.Features.Boundaries.Readers;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Programs.Projections;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.Aggregates;
using Bdgrz.Compliance.Features.Responsibilities.Commands;
using Bdgrz.Compliance.Features.Responsibilities.Events;
using Bdgrz.Compliance.Features.Responsibilities.Queries;
using Bdgrz.Compliance.Features.Snapshots.Commands;
using Bdgrz.Compliance.Features.Snapshots.Events;
using Bdgrz.Compliance.Features.Snapshots.Queries;
using Bdgrz.Compliance.Features.Snapshots.Readers;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Readers;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class ScopeResponsibilityIndependenceTests
{
    [Theory]
    [InlineData("assign", false, "client_personnel", "http")]
    [InlineData("revoke", false, "client_personnel", "http")]
    [InlineData("freeze", false, "client_personnel", "http")]
    [InlineData("amend", false, "client_personnel", "http")]
    public async Task ShouldPreserveRetainedSourcesGivenDeniedHistoricalAttestManagementWrite(string operation,
        bool closed, string affiliation, string transport)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(affiliation);
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Tenant, fixture.User, closed);
        var before = await fixture.ManagementEventsAsync();

        // Act
        var result = await fixture.ExecuteAsync(operation, transport);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("Attest", result.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(before, await fixture.ManagementEventsAsync());
        var boundary = await ProgramManagementServices.HydrateAsync(fixture.Provider, new BoundaryRules(fixture.Tenant, fixture.DraftBoundary));
        Assert.Null(Assert.Single(boundary.GetResponsibilitySet(fixture.Scope).ReadAssignments()).RevokedAt);
    }

    [Theory]
    [InlineData("assign")]
    [InlineData("revoke")]
    [InlineData("freeze")]
    [InlineData("amend")]
    public async Task ShouldRetainManagementWriteGivenActualAdvisoryHistoryAndOrdinaryGrants(string operation)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Tenant, fixture.User, true, "advisory");
        var before = await fixture.ManagementEventsAsync();

        // Act
        var result = await fixture.ExecuteAsync(operation);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(before + 1, await fixture.ManagementEventsAsync());
    }

    [Fact]
    public async Task ShouldRetainManagementWritesGivenOnlyAnotherClientsActualAttestHistory()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, Uuid.CreateVersion4(), fixture.User, true);

        // Act
        var assignment = await fixture.ExecuteAsync("assign");
        var snapshot = await fixture.ExecuteAsync("freeze");

        // Assert
        Assert.True(assignment.IsSuccess, assignment.Error?.Message);
        Assert.True(snapshot.IsSuccess, snapshot.Error?.Message);
    }

    [Fact]
    public async Task ShouldPreserveSnapshotReadVerificationAndManifestGivenHistoricalAttestIdentity()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Tenant, fixture.User, true);
        var before = await fixture.ManagementEventsAsync();

        // Act
        var read = await fixture.SendAsync(new GetSnapshot(fixture.Tenant, fixture.Snapshot));
        var verify = await fixture.SendAsync(new VerifyProgramScopeSnapshot(fixture.Tenant, fixture.Snapshot));
        var manifest = await fixture.SendAsync(new RegenerateProgramScopeSnapshotManifest(fixture.Tenant, fixture.Snapshot));
        var responsibilities = await fixture.SendAsync(new ListResponsibilities(fixture.Tenant,
            "boundary", fixture.DraftBoundary, fixture.Scope.VersionId, fixture.Scope.Revision, 1));

        // Assert
        Assert.True(read.IsSuccess, read.Error?.Message);
        Assert.True(verify.IsSuccess, verify.Error?.Message);
        Assert.True(verify.Value.Verified);
        Assert.True(manifest.IsSuccess, manifest.Error?.Message);
        Assert.True(responsibilities.IsSuccess, responsibilities.Error?.Message);
        Assert.Null(Assert.Single(responsibilities.Value.Assignments).RevokedAt);
        Assert.Equal(before, await fixture.ManagementEventsAsync());
    }

    [Fact]
    public async Task ShouldPreserveOrdinaryGrantDenialGivenNoHistoricalAttestAssignment()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        fixture.Permissions.Allowed = false;
        var before = await fixture.ManagementEventsAsync();

        // Act
        var assignment = await fixture.ExecuteAsync("assign");
        var snapshot = await fixture.ExecuteAsync("freeze");

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, assignment.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, snapshot.Error?.Kind);
        Assert.Equal(before, await fixture.ManagementEventsAsync());
    }

    sealed class Fixture : IAsyncDisposable
    {
        CassieRepositoryTestDatabase _database = null!;
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid User { get; } = Uuid.CreateVersion4();
        Uuid Assignee { get; } = Uuid.CreateVersion4();
        Uuid Replacement { get; } = Uuid.CreateVersion4();
        Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid DraftBoundary { get; } = Uuid.CreateVersion4();
        Uuid DraftVersion => Uuid.CreateVersion5(DraftBoundary, "draft-1");
        Uuid ApprovedBoundary { get; } = Uuid.CreateVersion4();
        Uuid ApprovedVersion => Uuid.CreateVersion5(ApprovedBoundary, "draft-1");
        Uuid Assignment { get; set; }
        public Uuid Snapshot { get; private set; }
        public ServiceProvider Provider { get; private set; } = null!;
        public Permissions Permissions { get; } = new();
        public ResponsibilityScope Scope => new("boundary", DraftBoundary, DraftVersion, 1);

        public static async Task<Fixture> CreateAsync(string affiliation = "client_personnel")
        {
            var fixture = new Fixture { _database = await CassieRepositoryTestDatabase.OpenAsync() };
            try
            {
                await fixture.InitializeAsync(affiliation);
                return fixture;
            }
            catch (Exception original)
            {
                try
                {
                    await fixture.DisposeAsync();
                }
                catch (Exception cleanup)
                {
                    original.Data["Compliance.FixtureCleanupException"] = cleanup;
                }
                throw;
            }
        }

        async Task InitializeAsync(string affiliation)
        {
            var fixture = this;
            var services = new ServiceCollection();
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = fixture._database.ConnectionString
            }).Build(), developerAuthentication: true);
            var store = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(store);
            services.AddSingleton<IDomainEventReader>(store);
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton<IPermissionAuthorizer>(fixture.Permissions);
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(fixture.Permissions));
            services.AddSingleton<ITenantActivity, ActiveTenant>();
            services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships(fixture.Tenant, affiliation));
            fixture.Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            var now = DateTimeOffset.UtcNow.AddDays(-1);
            var author = RbacIds.Member(fixture.Tenant, Uuid.CreateVersion4());
            var reviewer = RbacIds.Member(fixture.Tenant, Uuid.CreateVersion4());
            await ProgramManagementServices.SeedAsync(fixture.Provider, new ProgramRules(fixture.Tenant, fixture.Program), program =>
            {
                Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null), author, "Client author", now));
                return Result.Success;
            });
            await ProgramManagementServices.SeedAsync(fixture.Provider, new BoundaryRules(fixture.Tenant, fixture.DraftBoundary), boundary =>
                boundary.Create(fixture.Program, fixture.DraftVersion, new BoundaryContent("Draft source", "readiness", ["security"], []), author, "Client author", now));
            await ProgramManagementServices.SeedAsync(fixture.Provider, new BoundaryRules(fixture.Tenant, fixture.ApprovedBoundary), boundary =>
            {
                Assert.True(boundary.Create(fixture.Program, fixture.ApprovedVersion,
                    new BoundaryContent("Approved source", "readiness", ["security"], []), author, "Client author", now).IsSuccess);
                var decision = Uuid.CreateVersion4();
                Assert.Null(boundary.Review(fixture.ApprovedVersion, 1, decision, "accept", "Reviewed", reviewer, "Client reviewer", now));
                Assert.Null(boundary.Approve(fixture.ApprovedVersion, 1, Uuid.CreateVersion4(), decision,
                    new DateOnly(2026, 10, 1), "Approved", "synthetic-impact", reviewer, "Client reviewer", now));
                return Result.Success;
            });
            foreach (var user in new[] { fixture.Assignee, fixture.Replacement })
                await ProgramManagementServices.SeedAsync(fixture.Provider, new Member(fixture.Tenant, user), member => member.Register());
            await fixture.CatchUpAsync();
            await using var verificationScope = fixture.Provider.CreateAsyncScope();
            Assert.NotNull(await verificationScope.ServiceProvider.GetRequiredService<IProgramDirectoryReader>()
                .GetAsync(fixture.Tenant, fixture.Program));
            var assigned = await fixture.AssignAsync(fixture.Assignee);
            Assert.True(assigned.IsSuccess, assigned.Error?.Message);
            var source = await ProgramManagementServices.HydrateAsync(fixture.Provider, new BoundaryRules(fixture.Tenant, fixture.DraftBoundary));
            fixture.Assignment = Assert.Single(source.GetResponsibilitySet(fixture.Scope).ReadAssignments()).AssignmentId;
            var frozen = await fixture.SendAsync(new FreezeProgramScopeSnapshot(fixture.Tenant, fixture.Program, 1,
                fixture.ApprovedBoundary, fixture.ApprovedVersion));
            Assert.True(frozen.IsSuccess, frozen.Error?.Message);
            fixture.Snapshot = frozen.Value.SnapshotId;
            await fixture.CatchUpAsync();
        }

        RequestDispatchContext Context(string transport = "http") => new(ProgramManagementServices.Actor(User),
            transport == "mcp" ? new McpInvocation("synthetic.management")
                : new HttpInvocation("POST", "/synthetic/management", "/synthetic/management", "synthetic"));

        public async Task<Result<T>> SendAsync<T>(IRequest<T> request, string transport = "http")
        {
            await using var scope = Provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request, Context(transport), CancellationToken.None);
        }

        async Task<Result> SendAsync(IRequest request, string transport = "http")
        {
            await using var scope = Provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request, Context(transport), CancellationToken.None);
        }

        async Task<Result> OutcomeAsync<T>(IRequest<T> request, string transport)
        {
            var result = await SendAsync(request, transport);
            return result.IsSuccess ? Result.Success : Result.Failure(result.Error!);
        }

        Task<Result> AssignAsync(Uuid assignee, string transport = "http") => SendAsync(new AssignResponsibility(Uuid.CreateVersion4(), Tenant, assignee,
            ResponsibilityType.ControlOwner, "boundary", DraftBoundary, DraftVersion, 1, DateTimeOffset.UtcNow, null, []), transport);

        public Task<Result> ExecuteAsync(string operation, string transport = "http") => operation switch
        {
            "assign" => AssignAsync(Replacement, transport),
            "revoke" => SendAsync(new RevokeResponsibility(Uuid.CreateVersion4(), Tenant, "boundary", DraftBoundary, DraftVersion, 1, Assignment, "Reassigned responsibility"), transport),
            "freeze" => OutcomeAsync(new FreezeProgramScopeSnapshot(Tenant, Program, 1, ApprovedBoundary, ApprovedVersion), transport),
            "amend" => OutcomeAsync(new AmendProgramScopeSnapshot(Tenant, Snapshot, Program, 1, ApprovedBoundary, ApprovedVersion, "Reviewed amendment"), transport),
            _ => throw new InvalidOperationException(operation)
        };

        public async Task<int> ManagementEventsAsync()
        {
            var count = 0;
            await foreach (var record in Provider.GetRequiredService<IDomainEventReader>().ReadAsync(
                EventStreamPattern.ForPattern(Tenant.ToString()), EventCursor.Start, CancellationToken.None))
                if (record.Event is ResponsibilityAssigned or ResponsibilityRevoked or SnapshotFrozen)
                    count++;
            return count;
        }

        async Task CatchUpAsync()
        {
            await using var scope = Provider.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var programs = services.GetRequiredService<IProgramDirectoryProjection>();
            var boundaries = services.GetRequiredService<IBoundaryDirectoryProjection>();
            var snapshots = services.GetRequiredService<ISnapshotDirectoryProjection>();
            var responsibilities = services.GetRequiredService<IResponsibilitySetProjection>();
            await ProjectAsync("ProgramDirectory", null, programs, programs.ApplyAsync,
                await services.GetRequiredService<IProgramDirectoryReader>().LoadCheckpointAsync(Tenant));
            await ProjectAsync("BoundaryDirectoryV3", null, boundaries, boundaries.ApplyAsync,
                await services.GetRequiredService<IBoundaryDirectoryReader>().LoadCheckpointAsync(Tenant));
            await ProjectAsync("SnapshotDirectory", "snapshots", snapshots, snapshots.ApplyAsync,
                await services.GetRequiredService<ISnapshotDirectoryReader>().LoadCheckpointAsync(Tenant));
            await ProjectAsync("ResponsibilitySetsV1", null, responsibilities, responsibilities.ApplyAsync,
                await responsibilities.LoadCheckpointAsync(new CheckpointIdentity("ResponsibilitySetsV1",
                    EventStreamPattern.ForPattern(Tenant.ToString()))));
            async Task ProjectAsync(string name, string? area, IProjectionStore store,
                Func<DomainEvent, CancellationToken, ValueTask> apply, ProjectionCheckpoint checkpoint)
            {
                var pattern = area is null ? EventStreamPattern.ForPattern(Tenant.ToString())
                    : EventStreamPattern.ForPattern(Tenant.ToString(), area);
                await using var batch = await store.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(name, pattern), checkpoint));
                var cursor = checkpoint.Cursor;
                await foreach (var record in services.GetRequiredService<IDomainEventReader>().ReadAsync(pattern, cursor, CancellationToken.None))
                {
                    await apply(record.Event, CancellationToken.None);
                    cursor = record.NextCursor;
                }
                await batch.CommitAsync(new ProjectionCheckpoint(cursor));
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (Provider is not null)
                    await Provider.DisposeAsync();
            }
            finally
            {
                await _database.DisposeAsync();
            }
        }
    }

    sealed class Permissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission, CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }

    sealed class Memberships(Uuid tenant, string affiliation) : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(tenantId == tenant.ToString() ? new TenantMembershipView(userId, tenant, affiliation) : null);
        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) => ValueTask.FromResult(tenantId == tenant.ToString());
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor, CancellationToken ct = default) => ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}

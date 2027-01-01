using Badger.Features.Boundaries.Projections;
using Badger.Features.Programs.Projections;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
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
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Queries;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
namespace Badger.Tests.Features.Providers.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class AttestProviderManagementWriteWallTests
{
    static readonly Uuid Tenant = Uuid.CreateVersion4();
    static readonly Uuid User = Uuid.CreateVersion4();

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ShouldDenyProviderAuthoringGivenActualAttestHistoryAndOrdinaryOrganizationGrant(bool revoked, bool mcp)
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements], ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(database);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked: revoked);
        await using var scope = provider.CreateAsyncScope();
        var providerId = Uuid.CreateVersion4();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new RecordProvider(providerId, Tenant, new ProviderContent("Supplier", "Supplier")),
            Context(mcp), CancellationToken.None);
        var retained = await ProgramManagementServices.HydrateAsync(provider, new Provider(Tenant, providerId));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("Attest", result.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(0UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldPreserveProviderReadsAndPreviewButDenyRevisionGivenHistoricalAttestAssignment()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements], ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(database);
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var providerId = Uuid.CreateVersion4();
        await NamedRecordFacts.SeedProviderAsync(provider, Tenant, providerId, new ProviderContent("Supplier", "Supplier"));
        await ProjectProvidersAsync(scope.ServiceProvider);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked: true);
        await ProjectSetupAsync(scope.ServiceProvider);

        // Act
        var revision = await bus.DispatchAsync(new ReviseProvider(Uuid.CreateVersion4(), Tenant, providerId, 1,
            new ProviderContent("Changed", "Supplier")), Context(), CancellationToken.None);
        var read = await bus.DispatchAsync(new GetProvider(Tenant, providerId), Context(), CancellationToken.None);
        var preview = await bus.DispatchAsync(new PreviewProviderChange(Tenant, providerId, 1,
            "renewal", new DateOnly(2027, 1, 1), "Review renewal"), Context(), CancellationToken.None);
        var retained = await scope.ServiceProvider.GetRequiredService<ProviderSource>()
            .GetAsync(Tenant, providerId, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, revision.Error?.Kind);
        Assert.True(read.IsSuccess, read.Error?.Message);
        Assert.True(preview.IsSuccess, preview.Error?.Message);
        Assert.Equal(1, retained!.Revision);
        Assert.Equal("Supplier", retained.Content.Name);
    }

    [Theory]
    [InlineData("advisory", true)]
    [InlineData("attest", false)]
    public async Task ShouldPermitProviderAuthoringGivenNoSameClientActualAttestHistory(string practice, bool sameClient)
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements], ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(database);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, sameClient ? Tenant : Uuid.CreateVersion4(), User,
            practice: practice);
        await using var scope = provider.CreateAsyncScope();
        var providerId = Uuid.CreateVersion4();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new RecordProvider(providerId, Tenant, new ProviderContent("Supplier", "Supplier")), Context(),
            CancellationToken.None);
        var retained = await ProgramManagementServices.HydrateAsync(provider, new Provider(Tenant, providerId));

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(providerId.ToString(), retained.Id.ToString());
        Assert.Equal(1L, retained.Generation);
        Assert.NotNull(retained.Pending);
    }

    static RequestDispatchContext Context(bool mcp = false) => new(ProgramManagementServices.Actor(User),
        mcp ? new McpInvocation("synthetic.provider") : new HttpInvocation("POST", "/synthetic", "/synthetic", "synthetic"));

    [Fact]
    public async Task ShouldDenyProviderAuthoringGivenNoOrdinaryOrganizationGrantAndNoAttestHistory()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements], ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(database, allowed: false);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new RecordProvider(Uuid.CreateVersion4(), Tenant, new ProviderContent("Supplier", "Supplier")), Context(),
            CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.DoesNotContain("Attest", result.Error!.Message, StringComparison.Ordinal);
    }

    static async Task ProjectProvidersAsync(IServiceProvider services)
    {
        var events = services.GetRequiredService<IDomainEventReader>();
        var projection = services.GetRequiredService<IProviderProjection>();
        var identity = new CheckpointIdentity("ProviderRegisterV1", EventStreamPattern.ForPattern(Tenant.ToString(), Provider.Area));
        var content = services.GetRequiredService<IImmutableContentStore>();
        await using var batch = await projection.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        var cursor = ProjectionCheckpoint.Start.Cursor;
        await foreach (var record in events.ReadAsync(identity.Pattern, cursor, CancellationToken.None))
        {
            if (record.Event is INamedRecordAppliedFact applied)
            {
                var bytes = await content.ReadVerifiedAsync(Tenant.ToString(), applied.ContentContent, CancellationToken.None);
                await projection.ApplyAsync(record.Event, System.Text.Json.JsonSerializer.Deserialize(bytes.Span,
                    ComplianceCoreJsonContext.Default.ProviderContent)!, CancellationToken.None);
            }
            cursor = record.NextCursor;
        }
        await batch.CommitAsync(new ProjectionCheckpoint(cursor));
    }

    static async Task ProjectSetupAsync(IServiceProvider services)
    {
        var events = services.GetRequiredService<IDomainEventReader>();
        var programs = services.GetRequiredService<IProgramDirectoryProjection>();
        var boundaries = services.GetRequiredService<IBoundaryDirectoryProjection>();
        var pattern = EventStreamPattern.ForPattern(Tenant.ToString());
        await using var programBatch = await programs.BeginAsync(new ProjectionBatchContext(
            new CheckpointIdentity("ProgramDirectory", pattern), ProjectionCheckpoint.Start));
        await using var boundaryBatch = await boundaries.BeginAsync(new ProjectionBatchContext(
            new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName, pattern), ProjectionCheckpoint.Start));
        var cursor = ProjectionCheckpoint.Start.Cursor;
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            await programs.ApplyAsync(record.Event, CancellationToken.None);
            await boundaries.ApplyAsync(record.Event, CancellationToken.None);
            cursor = record.NextCursor;
        }
        await programBatch.CommitAsync(new ProjectionCheckpoint(cursor));
        await boundaryBatch.CommitAsync(new ProjectionCheckpoint(cursor));
    }

    static ServiceProvider Compose(CassieRepositoryTestDatabase database, bool allowed = true)
    {
        var services = new ServiceCollection();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Cassie:ConnectionString"] = database.ConnectionString,
        }).Build(), developerAuthentication: true);
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton<ITenantActivity>(new ActiveTenant());
        services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships());
        services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(
            new RecordingPermissionAuthorizer(allowed)));
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    sealed class Memberships : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(tenantId == Tenant.ToString() && userId == User
                ? new TenantMembershipView(User, Tenant, "client_personnel") : null);
        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(tenantId == Tenant.ToString() && userId == User);
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}

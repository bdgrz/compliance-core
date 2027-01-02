using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Readers;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Projectors;
using Badger.Features.Applications.Queries;
using Badger.Features.Incidents.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
using Badger.Features.Content.Services;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportCompositionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldPreviewRetainedSourceOmissionGivenProductionCompositionAndCurrentImportAuthority(bool stageOnly)
    {
        // Arrange
        await using var fixture = new Fixture();
        var (batchId, originalBatchId, applicationId) = await fixture.SeedAsync();
        fixture.Permissions.StageOnly = stageOnly;

        // Act
        var result = await fixture.Bus.SendAsync(new PreviewMissingApplicationImportRows(fixture.Tenant, batchId), fixture.Actor, TestContext.Current.CancellationToken);
        var target = await fixture.Reader.HydrateApplicationAsync(fixture.Tenant, applicationId, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var missing = Assert.Single(result.Value!.Items);
        Assert.Equal("omitted", missing.SourceRecordId);
        Assert.Equal(originalBatchId, missing.LastObservedBatchId);
        Assert.Equal(applicationId, missing.ApplicationId);
        Assert.Equal("missing_from_source", missing.MatchState);
        Assert.Contains("missing_source_retirement_unavailable", missing.AcceptanceBlockers);
        Assert.Contains("retirement_impact_unavailable", missing.AcceptanceBlockers);
        Assert.True(target.IsCreated);
        Assert.False(target.IsRetired);
        Assert.Equal(1, target.Revision);
    }

    [Theory]
    [InlineData("nonmember", RequestErrorKind.NotFound)]
    [InlineData("foreign_tenant", RequestErrorKind.NotFound)]
    [InlineData("suspended", RequestErrorKind.NotFound)]
    [InlineData("deprovisioned", RequestErrorKind.NotFound)]
    [InlineData("firm_staff", RequestErrorKind.Forbidden)]
    [InlineData("missing_grant", RequestErrorKind.Forbidden)]
    public async Task ShouldDenyMissingPreviewGivenCurrentOwningImportAuthorityLost(string denial, RequestErrorKind expected)
    {
        // Arrange
        await using var fixture = new Fixture();
        var (batchId, _, _) = await fixture.SeedAsync();
        fixture.Memberships.State = denial;
        fixture.Permissions.Allowed = denial != "missing_grant";
        var tenant = denial == "foreign_tenant" ? Uuid.CreateVersion4() : fixture.Tenant;

        // Act
        var result = await fixture.Bus.SendAsync(new PreviewMissingApplicationImportRows(tenant, batchId), fixture.Actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error?.Kind);
    }

    internal sealed class Fixture : IAsyncDisposable
    {
        readonly ApplicationFixture _fixture;
        readonly AsyncServiceScope _scope;
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid User { get; } = Uuid.CreateVersion4();
        public ClaimsPrincipal Actor => new(new ClaimsIdentity([
            new Claim("iss", "bdgrz"), new Claim("sub", User.ToString())], "BdgrzSession"));
        public Permissions Permissions { get; } = new();
        public MembershipDirectory Memberships { get; }
        public IServiceProvider Provider => _fixture.Services;
        public IRequestBus Bus { get; }
        public IAggregateReader Reader { get; }

        public Fixture()
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance"
            }).Build();
            var store = new InMemoryEventStore();
            Memberships = new MembershipDirectory(Tenant, User);
            _fixture = new ApplicationFixture(builder =>
            {
                var services = builder.Services;
                TestHostEnvironment.AddTo(services);
                services.AddCompliance(configuration, developerAuthentication: true);
                services.AddSingleton<IEventStore>(store);
                services.AddSingleton<IAuthoritativeSnapshotReader>(new EventStoreSnapshotReader(store));
                services.AddSingleton<IKvClient>(new InMemoryKvClient());
                services.AddSingleton<IPermissionAuthorizer>(Permissions);
                services.AddSingleton<ITenantActivity>(new ActiveTenant());
                services.AddSingleton<ITenantMembershipDirectoryReader>(Memberships);
            });
            _scope = _fixture.Services.CreateAsyncScope();
            Bus = _scope.ServiceProvider.GetRequiredService<IRequestBus>();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        }

        public IImmutableContentStore Content => _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();

        /// <summary>Sends a personal HTTP 202 command, as the accepted routes do.</summary>
        public ValueTask<Result<Badger.Features.NativeOperations.Models.OperationAcceptedResponse>> SendPersonalAcceptedAsync(
            IRequest<Badger.Features.NativeOperations.Models.OperationAcceptedResponse> request) =>
            Bus.DispatchAsync(request, new RequestDispatchContext(Actor, new HttpInvocation("PUT", "/synthetic/import",
                "/synthetic/import", "synthetic")), CancellationToken.None);

        /// <summary>The staged rows of a batch, from its immutable rows manifest.</summary>
        public async Task<IReadOnlyList<ApplicationImportStagedRow>> RowsOfAsync(Uuid batchId) =>
            (await ApplicationImportContent.ReadAsync<ApplicationImportRowsManifest>(Content, Tenant,
                (await Reader.HydrateAsync(new ApplicationImportBatch(Tenant, batchId))).Staged!.RowsManifest)).Rows;

        public ValueTask<Result> SendPersonalAsync(IRequest request) => Bus.DispatchAsync(request,
            new RequestDispatchContext(Actor, new HttpInvocation("POST", "/synthetic/import", "/synthetic/import", "synthetic")), CancellationToken.None);

        public async Task<(Uuid BatchId, Uuid OriginalBatchId, Uuid ApplicationId)> SeedAsync(string coverage = "declared_complete", bool invalid = false)
        {
            var original = await Bus.SendAsync(new StageApplicationImport(Tenant, Uuid.CreateVersion4(),
                "manual", "applications", "partial", [new("omitted", "Observed application", "Purpose", null)]), Actor);
            Assert.True(original.IsSuccess, original.Error?.Message);
            var originalBatch = await Reader.HydrateAsync(new ApplicationImportBatch(Tenant, original.Value!.BatchId));
            var rows = await ApplicationImportContent.ReadAsync<ApplicationImportRowsManifest>(
                _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), Tenant,
                originalBatch.Staged!.RowsManifest, CancellationToken.None);
            var row = Assert.Single(rows.Rows);
            Assert.True((await SendPersonalAsync(new CorrelateApplicationImportRow(Uuid.CreateVersion4(), Tenant,
                originalBatch.Id, row.RowId, 1, "create_new", null, null, "New source identity"))).IsSuccess);
            var accepted = await Bus.DispatchAsync(new AcceptApplicationImport(Uuid.CreateVersion4(), Tenant,
                originalBatch.Id, 2), new RequestDispatchContext(Actor, new HttpInvocation("PUT", "/synthetic/import",
                "/synthetic/import", "synthetic")), CancellationToken.None);
            Assert.True(accepted.IsSuccess, accepted.Error?.Message);
            var run = await ApplicationImportProcessSupport.RunAsync(_fixture.Services, _scope.ServiceProvider, Tenant,
                originalBatch.Id);
            Assert.Equal(Badger.Features.Processes.Processes.ProcessState.Completed, run.State);
            var published = await Reader.HydrateAsync(new ApplicationImportBatch(Tenant, originalBatch.Id));
            Assert.Equal("committed", published.State);
            var plan = await ApplicationImportContent.ReadAsync<ImportFrozenPlanIntent>(
                _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), Tenant,
                published.Plan!.FrozenPlan, CancellationToken.None);
            var applicationId = Assert.Single(await ApplicationImportContent.ReadSelectionAsync<ApplicationImportPlannedRow>(
                _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), Tenant, plan.Rows)).ApplicationId;
            await CatchUpApplicationDirectoryAsync();
            var staged = await Bus.SendAsync(new StageApplicationImport(Tenant, Uuid.CreateVersion4(),
                "manual", "applications", coverage, [new("present", invalid ? "" : "Present application", "Purpose", null)]), Actor);
            Assert.True(staged.IsSuccess, staged.Error?.Message);
            await CatchUpImportDirectoryAsync();
            return (staged.Value!.BatchId, originalBatch.Id, applicationId);
        }

        /// <summary>Projects every committed import fact into the import directory, resuming from its checkpoint.</summary>
        public async Task CatchUpImportDirectoryAsync()
        {
            await _fixture.RunProcessorUntilIdleAsync<ApplicationImportProjector>(
                new TenantId(Tenant.ToString()), TestContext.Current.CancellationToken);
        }

        async Task CatchUpApplicationDirectoryAsync()
        {
            var tenant = new TenantId(Tenant.ToString());
            await _fixture.RunProcessorUntilIdleAsync<ApplicationDirectoryProjector>(tenant,
                TestContext.Current.CancellationToken);
            await _fixture.RunProcessorUntilIdleAsync<ApplicationIncomingRelationshipProjector>(tenant,
                TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _fixture.DisposeAsync();
        }
    }

    internal sealed class Permissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public bool StageOnly { get; set; }
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed &&
            (permission == RbacPermissions.ApplicationImportStage ||
             !StageOnly && permission == RbacPermissions.ApplicationInventoryManage));
    }

    internal sealed class MembershipDirectory(Uuid tenant, Uuid user) : ITenantMembershipDirectoryReader
    {
        public string State { get; set; } = "active";
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(State != "nonmember" && tenantId == tenant.ToString() && userId == user
                ? new TenantMembershipView(userId, tenant, State == "firm_staff" ? "firm_staff" : "client_personnel",
                    IsSuspended: State == "suspended", IsDeprovisioned: State == "deprovisioned") : null);
        public async ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            await GetAsync(tenantId, userId, ct) is { IsSuspended: false, IsDeprovisioned: false };
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }

    sealed class ActiveTenant : ITenantActivity
    {
        public ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default) => ValueTask.FromResult(true);
    }
}

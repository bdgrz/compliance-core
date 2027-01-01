using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Content.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Contracts;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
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
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.Applications.Readers;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AttestAccessReviewWriteWallTests
{
    [Theory]
    [InlineData("client_personnel", false)]
    [InlineData("client_personnel", true)]
    [InlineData("guest", false)]
    [InlineData("guest", true)]
    public async Task ShouldDenyPopulationManagementGivenActualAttestHistoryAndRelinkedCurrentMembership(string affiliation, bool mcp)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(affiliation);
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId, fixture.Source.ManagerUserId);

        // Act
        var result = await fixture.SendAsync(fixture.Source.ManagerUserId, fixture.Open(), mcp);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(RequestErrorKind.Forbidden, result.Error.Kind);
        Assert.Contains("Attest", result.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldDenyPopulationManagementGivenRevokedActualAttestHistory()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId, fixture.Source.ManagerUserId, revoked: true);

        // Act
        var result = await fixture.SendAsync(fixture.Source.ManagerUserId, fixture.Open());

        // Assert
        Assert.NotNull(result.Error);
        Assert.Equal(RequestErrorKind.Forbidden, result.Error.Kind);
    }

    [Fact]
    public async Task ShouldRetainPopulationAndAllowReadGivenOrdinaryClientManagementAuthority()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();

        // Act
        var result = await fixture.SendAsync(fixture.Source.ManagerUserId, fixture.Open());
        var read = await fixture.SendAsync(fixture.Source.ManagerUserId,
            new GetAccessPopulation(fixture.Source.TenantId, result.Value!.PopulationId));

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.True(read.IsSuccess, read.Error?.Message);
        Assert.Equal(result.Value.PopulationId, read.Value!.PopulationId);
    }

    [Fact]
    public async Task ShouldPermitClientManagementGivenSameCanonicalUserAttestHistoryInDifferentTenant()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, Uuid.CreateVersion4(), fixture.Source.ManagerUserId);

        // Act
        var result = await fixture.SendAsync(fixture.Source.ManagerUserId, fixture.Open());

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldPermitClientManagementGivenActualAdvisoryHistoryForSameClient()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId,
            fixture.Source.ManagerUserId, practice: "advisory");

        // Act
        var result = await fixture.SendAsync(fixture.Source.ManagerUserId, fixture.Open());

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldRetainPersonalAccessDecisionGivenOrdinaryAssignedReviewerWithoutAttestHistory()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var (populationId, _) = await fixture.Source.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.Source.ClassifyStandardAsync(populationId);
        var launched = await fixture.Source.LaunchAsync(populationId);
        var campaign = await fixture.Source.CampaignAsync(launched.CampaignId);
        var itemId = AccessReviewCampaignFacts.ItemId(campaign, "ada", "deploy");

        // Act
        var success = (await fixture.SendAsync(fixture.Source.ReviewerUserId,
            fixture.Source.Decision(launched.CampaignId, itemId, 1, "keep", "Reviewed"))).IsSuccess;
        var retained = await fixture.SendAsync(fixture.Source.ReviewerUserId,
            new GetAccessReviewCampaign(fixture.Source.TenantId, launched.CampaignId));

        // Assert
        Assert.True(success);
        Assert.True(retained.IsSuccess);
        Assert.Equal("decided", Assert.Single(retained.Value!.Items, item => item.Item.ItemId == itemId).Status);
    }

    [Fact]
    public async Task ShouldDenyAssignedAccessDecisionGivenActualAttestHistoryDespitePersonalHttpAndReviewAssignment()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var (populationId, _) = await fixture.Source.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.Source.ClassifyStandardAsync(populationId);
        var launched = await fixture.Source.LaunchAsync(populationId);
        var campaign = await fixture.Source.CampaignAsync(launched.CampaignId);
        var itemId = AccessReviewCampaignFacts.ItemId(campaign, "ada", "deploy");
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId, fixture.Source.ReviewerUserId);
        var before = await fixture.SendAsync(fixture.Source.ReviewerUserId,
            new GetAccessReviewCampaign(fixture.Source.TenantId, launched.CampaignId));
        var preview = await fixture.SendAsync(fixture.Source.ReviewerUserId,
            new PreviewBulkAccessDecision(fixture.Source.TenantId, launched.CampaignId, [itemId], "keep"));

        // Act
        var error = (await fixture.SendAsync(fixture.Source.ReviewerUserId,
            fixture.Source.Decision(launched.CampaignId, itemId, 1, "keep", "Reviewed"))).Error;
        var after = await fixture.SendAsync(fixture.Source.ReviewerUserId,
            new GetAccessReviewCampaign(fixture.Source.TenantId, launched.CampaignId));

        // Assert
        Assert.True(before.IsSuccess);
        Assert.True(preview.IsSuccess);
        Assert.NotNull(error);
        Assert.Equal(RequestErrorKind.Forbidden, error.Kind);
        Assert.True(after.IsSuccess);
        Assert.Equal(before.Value!.Revision, after.Value!.Revision);
        Assert.All(after.Value.Items, item => Assert.Equal("unresolved", item.Status));
        Assert.All(after.Value.Items, item => Assert.Equal(1, item.Revision));
    }

    sealed class Fixture(AccessReviewFixture source, ServiceProvider provider) : IAsyncDisposable
    {
        public AccessReviewFixture Source { get; } = source;
        public ServiceProvider Provider { get; } = provider;

        public static async Task<Fixture> CreateAsync(string affiliation = "client_personnel")
        {
            var source = await AccessReviewFixture.CreateAsync();
            var events = source.Provider.GetRequiredService<IEventStore>();
            var services = new ServiceCollection();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance"
            }).Build();
            services.AddCompliance(configuration, developerAuthentication: true);
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>((IDomainEventReader)events);
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton(source.Provider.GetRequiredService<IImmutableContentStore>());
            services.AddSingleton<IPermissionAuthorizer>(source.Permissions);
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(
                new PermissionBackedAccessGrantPermissionAuthorizer(source.Permissions));
            services.AddSingleton<IAccessReviewSources>(source.Sources);
            services.AddSingleton<IApplicationDirectoryReader>(source.Applications);
            services.AddSingleton<ITenantActivity>(new ActiveTenant());
            services.AddSingleton<ITenantMembershipDirectoryReader>(new MembershipDirectory(source.TenantId, affiliation));
            return new Fixture(source, services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true }));
        }

        public OpenAccessPopulation Open() => new(Uuid.CreateVersion4(), Source.TenantId, Source.ApplicationId, Source.InstanceId, 1,
            AccessReviewFixture.Observed, "Synthetic observed export");

        public async Task<Result<T>> SendAsync<T>(Uuid userId, IRequest<T> request, bool mcp = false)
        {
            await using var scope = Provider.CreateAsyncScope();
            var context = new RequestDispatchContext(ProgramManagementServices.Actor(userId),
                mcp ? new McpInvocation("synthetic.access-review") : new HttpInvocation("POST", "/synthetic", "/synthetic", "synthetic"));
            return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request, context, CancellationToken.None);
        }

        public async ValueTask DisposeAsync()
        {
            await Provider.DisposeAsync();
            await Source.DisposeAsync();
        }
    }

    sealed class MembershipDirectory(Uuid tenantId, string affiliation) : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenant, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(tenant == tenantId.ToString() ? new TenantMembershipView(userId, tenantId, affiliation) : null);
        public ValueTask<bool> IsMemberAsync(string tenant, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(tenant == tenantId.ToString());
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenant, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}

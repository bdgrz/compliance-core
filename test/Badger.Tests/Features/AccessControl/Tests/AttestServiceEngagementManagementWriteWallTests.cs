using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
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
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class AttestServiceEngagementManagementWriteWallTests
{
    static readonly Uuid Tenant = Uuid.CreateVersion4();
    static readonly Uuid OtherTenant = Uuid.CreateVersion4();
    static readonly Uuid User = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("create", "http")]
    [InlineData("create", "mcp")]
    [InlineData("amend", "http")]
    [InlineData("amend", "mcp")]
    [InlineData("close", "http")]
    [InlineData("close", "mcp")]
    [InlineData("evaluate", "http")]
    [InlineData("evaluate", "mcp")]
    [InlineData("propose", "http")]
    [InlineData("propose", "mcp")]
    [InlineData("withdraw", "http")]
    [InlineData("withdraw", "mcp")]
    [InlineData("record_service", "http")]
    [InlineData("record_service", "mcp")]
    [InlineData("revoke", "http")]
    [InlineData("revoke", "mcp")]
    public async Task ShouldDenyClientIndependenceWriteGivenRetainedSameTenantAttestHistoryWithoutAppending(
        string operation, string transport)
    {
        // Arrange
        await using var provider = Compose();
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked: true);
        var before = await TenantEventCountAsync(provider, Tenant);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var error = await DispatchAsync(scope.ServiceProvider, operation, transport);
        var after = await TenantEventCountAsync(provider, Tenant);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, error?.Kind);
        Assert.Contains("Attest", error!.Message, StringComparison.Ordinal);
        Assert.Equal(before, after);
    }

    [Theory]
    [InlineData("advisory", true)]
    [InlineData("attest", false)]
    public async Task ShouldAllowClientIndependenceWriteGivenOnlyAdvisoryOrOtherTenantAttestHistory(
        string practice, bool historyBelongsToTenant)
    {
        // Arrange
        await using var provider = Compose();
        var historyTenant = historyBelongsToTenant ? Tenant : OtherTenant;
        var prior = await AttestAssignmentHistoryFixture.SeedAndReturnAsync(provider, historyTenant, User,
            revoked: true, practice);
        await FirmStaffFacts.RegisterAsync(provider, prior.StaffMemberId, User, prior.Practice,
            "Synthetic staff directory source",
            ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Synthetic directory operator"), Now);
        await using var scope = provider.CreateAsyncScope();
        var engagementId = Uuid.CreateVersion4();
        var request = new CreateServiceEngagement(Tenant, engagementId, 0,
            new ServiceEngagementDraftContent(prior.Practice, "Synthetic service scope", new DateOnly(2026, 1, 1),
                new DateOnly(2026, 12, 31), prior.StaffMemberId));

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            Context("create", "http"), CancellationToken.None);
        var retained = await ProgramManagementServices.HydrateAsync(provider,
            new ServiceEngagementIndependence(Tenant, engagementId));

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(1UL, retained.Revision);
        Assert.Equal("Synthetic service scope", result.Value!.Content.Scope);
    }

    [Fact]
    public async Task ShouldPreserveClientManagementGrantRequirementGivenNoAttestHistory()
    {
        // Arrange
        await using var provider = Compose(permitted: false);
        await using var scope = provider.CreateAsyncScope();
        var before = await TenantEventCountAsync(provider, Tenant);

        // Act
        var error = await DispatchAsync(scope.ServiceProvider, "create", "http");
        var after = await TenantEventCountAsync(provider, Tenant);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, error?.Kind);
        Assert.DoesNotContain("Attest", error!.Message, StringComparison.Ordinal);
        Assert.Equal(before, after);
    }

    [Fact]
    public void ShouldMarkOnlyClientOwnedIndependenceMutationsForAttestManagementWallGivenRequestTypes()
    {
        // Arrange
        var requests = new[]
        {
            typeof(CreateServiceEngagement),
            typeof(AmendServiceEngagement),
            typeof(CloseServiceEngagement),
            typeof(EvaluateClientIndependence),
            typeof(ProposeServiceEngagementStaff),
            typeof(WithdrawServiceEngagementStaffProposal),
            typeof(RecordNonattestService),
            typeof(RevokeServiceEngagementActualStaff),
            typeof(AcknowledgeEngagementManagement),
        };

        // Act
        var marked = requests.Where(type => typeof(IClientManagementMutationRequest).IsAssignableFrom(type)).ToArray();

        // Assert
        Assert.Equal(requests.OrderBy(type => type.FullName), marked.OrderBy(type => type.FullName));
        Assert.False(typeof(IClientManagementMutationRequest).IsAssignableFrom(typeof(AcceptServiceEngagement)));
        Assert.False(typeof(IClientManagementMutationRequest).IsAssignableFrom(typeof(ReviseIndependenceRules)));
        Assert.False(typeof(IClientManagementMutationRequest).IsAssignableFrom(typeof(GetServiceEngagement)));
    }

    static async Task<RequestError?> DispatchAsync(IServiceProvider services, string operation, string transport)
    {
        var bus = services.GetRequiredService<IRequestBus>();
        var context = Context(operation, transport);
        return operation switch
        {
            "create" => (await bus.DispatchAsync(new CreateServiceEngagement(Tenant, Uuid.CreateVersion4(), 0,
                Content), context, CancellationToken.None)).Error,
            "amend" => (await bus.DispatchAsync(new AmendServiceEngagement(Uuid.CreateVersion4(), Tenant,
                Uuid.CreateVersion4(), 0, Content), context, CancellationToken.None)).Error,
            "close" => (await bus.DispatchAsync(new CloseServiceEngagement(Uuid.CreateVersion4(), Tenant,
                Uuid.CreateVersion4(), 0, "Synthetic close reason"), context, CancellationToken.None)).Error,
            "evaluate" => (await bus.DispatchAsync(new EvaluateClientIndependence(Tenant, Uuid.CreateVersion4(), 1,
                new DateOnly(2026, 1, 1), 0), context, CancellationToken.None)).Error,
            "propose" => (await bus.DispatchAsync(new ProposeServiceEngagementStaff(Uuid.CreateVersion4(), Tenant,
                Uuid.CreateVersion4(), Uuid.CreateVersion4(), 0), context, CancellationToken.None)).Error,
            "withdraw" => (await bus.DispatchAsync(new WithdrawServiceEngagementStaffProposal(Uuid.CreateVersion4(),
                Tenant, Uuid.CreateVersion4(), Uuid.CreateVersion4(), 0, "Synthetic withdrawal reason"), context,
                CancellationToken.None)).Error,
            "record_service" => (await bus.DispatchAsync(new RecordNonattestService(Tenant, Uuid.CreateVersion4(), 0,
                new NonattestServiceContent(Uuid.CreateVersion4(), "readiness", new DateOnly(2026, 1, 1), null,
                    [], false, "Synthetic service source")), context, CancellationToken.None)).Error,
            "revoke" => (await bus.DispatchAsync(new RevokeServiceEngagementActualStaff(Uuid.CreateVersion4(), Tenant,
                Uuid.CreateVersion4(), Uuid.CreateVersion4(), 0, "Synthetic revocation reason"), context,
                CancellationToken.None)).Error,
            _ => throw new InvalidOperationException(operation),
        };
    }

    static ServiceEngagementDraftContent Content => new("advisory", "Synthetic scope", new DateOnly(2026, 1, 1),
        new DateOnly(2026, 12, 31), Uuid.CreateVersion4());

    static RequestDispatchContext Context(string operation, string transport) => new(
        ProgramManagementServices.Actor(User), transport == "http"
            ? new HttpInvocation("POST", $"/synthetic/{operation}", $"/synthetic/{operation}", operation)
            : new McpInvocation($"bdgrz.service_engagement.{operation}"));

    static async Task<long> TenantEventCountAsync(IServiceProvider provider, Uuid tenant)
    {
        long count = 0;
        var events = provider.GetRequiredService<IDomainEventReader>();
        await foreach (var _ in events.ReadAsync(EventStreamPattern.ForPattern(tenant.ToString()), EventCursor.Start,
            CancellationToken.None))
            count++;
        return count;
    }

    static ServiceProvider Compose(bool permitted = true)
    {
        var services = new ServiceCollection();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
        }).Build(), developerAuthentication: true);
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton<ITenantActivity>(new ActiveTenant());
        services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships());
        services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(permitted));
        services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(
            new RecordingPermissionAuthorizer(permitted)));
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

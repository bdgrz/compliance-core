using System.Security.Claims;
using Cntryl.Fitz.Extensions;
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
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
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
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

/// <summary>
///     Runs <see cref="ListMyTenants" /> through Portia's real composed lifecycle — confirms
///     <see cref="ListMyTenantsAuthorizer" /> is actually wired to it, and that the handler resolves
///     only the calling user's own memberships by fanning out across active tenants.
/// </summary>
public sealed class ListMyTenantsRequestScenarioTests
{
    static readonly Uuid CallerUserId = Uuid.CreateVersion4();
    static readonly Uuid OtherUserId = Uuid.CreateVersion4();
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid OtherTenantId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldDenyGivenAnActorWithoutABdgrzIdentity()
    {
        // Arrange
        await using var provider = BuildProvider(
            new FakeTenantDirectory(), new FakeTenantMembershipDirectoryReader(), new FakeTenantDirectoryReader());

        await RequestScenario.For(provider)
            .GivenActor(RequestActor.Anonymous)
            // Act
            .When(new ListMyTenants(), TestContext.Current.CancellationToken)
            // Assert
            .ExpectDenied(RequestErrorKind.Unauthorized)
            .ExpectNotHandled();
    }

    [Fact]
    public async Task ShouldReturnOwnTenantsGivenMemberQuery()
    {
        // Arrange
        var activeTenants = new FakeTenantDirectory(TenantId, OtherTenantId);
        var memberships = new FakeTenantMembershipDirectoryReader();
        memberships.Members[TenantId] = [CallerUserId];
        memberships.Members[OtherTenantId] = [OtherUserId];
        var tenants = new FakeTenantDirectoryReader();
        tenants.ById[TenantId] = new TenantView(TenantId, "Acme", "acme");
        tenants.ById[OtherTenantId] = new TenantView(OtherTenantId, "Other", "other");
        await using var provider = BuildProvider(activeTenants, memberships, tenants);
        await SeedMemberAsync(provider, TenantId, CallerUserId);

        // Act
        var scenario = await RequestScenario.For(provider)
            .GivenActor(BdgrzActor(CallerUserId))
            .When(new ListMyTenants(), TestContext.Current.CancellationToken).ExpectAuthorized()
            .ExpectHandled()
            .ExpectSuccess();

        // Assert
        var summary = Assert.Single(scenario.Value.Items);
        Assert.Equal(TenantId, summary.TenantId);
        Assert.Equal("Acme", summary.Name);
        Assert.Equal("acme", summary.Slug);
    }

    [Fact]
    public async Task ShouldPaginateTenantsGivenReturnedCursor()
    {
        // Arrange
        var tenantIds = new[] { Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4() };
        var activeTenants = new FakeTenantDirectory(tenantIds);
        var memberships = new FakeTenantMembershipDirectoryReader();
        memberships.Members[tenantIds[0]] = [CallerUserId];
        memberships.Members[tenantIds[1]] = [CallerUserId];
        memberships.Members[tenantIds[2]] = [CallerUserId];
        var tenants = new FakeTenantDirectoryReader();
        foreach (var tenantId in tenantIds)
        {
            tenants.ById[tenantId] = new TenantView(tenantId, tenantId.ToString(), tenantId.ToString());
        }

        await using var provider = BuildProvider(activeTenants, memberships, tenants);
        foreach (var tenantId in tenantIds)
            await SeedMemberAsync(provider, tenantId, CallerUserId);
        var seen = new List<Uuid>();
        string? cursor = null;

        // Act
        do
        {
            var scenario = await RequestScenario.For(provider)
                .GivenActor(BdgrzActor(CallerUserId))
                .When(new ListMyTenants(Limit: 1, Cursor: cursor), TestContext.Current.CancellationToken).ExpectSuccess();
            seen.AddRange(scenario.Value.Items.Select(item => item.TenantId));
            cursor = scenario.Value.NextCursor;
        } while (cursor is not null);

        // Assert
        Assert.Equal(tenantIds.OrderBy(id => id.ToString(), StringComparer.Ordinal), seen);
    }

    [Fact]
    public async Task ShouldSkipMembershipGivenTenantProjectionLag()
    {
        // Arrange
        var activeTenants = new FakeTenantDirectory(TenantId);
        var memberships = new FakeTenantMembershipDirectoryReader();
        memberships.Members[TenantId] = [CallerUserId];
        var tenants = new FakeTenantDirectoryReader();
        await using var provider = BuildProvider(activeTenants, memberships, tenants);
        await SeedMemberAsync(provider, TenantId, CallerUserId);

        // Act
        var scenario = await RequestScenario.For(provider)
            .GivenActor(BdgrzActor(CallerUserId))
            .When(new ListMyTenants(), TestContext.Current.CancellationToken).ExpectAuthorized()
            .ExpectHandled()
            .ExpectSuccess();

        // Assert
        Assert.Empty(scenario.Value.Items);
    }

    static ServiceProvider BuildProvider(
        ITenantDirectory activeTenants,
        ITenantMembershipDirectoryReader memberships,
        ITenantDirectoryReader tenants)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton(activeTenants);
        services.AddSingleton(memberships);
        services.AddSingleton(tenants);
        services.AddPortia()
            .AddRequestHandler<ListMyTenantsHandler>()
            .AddRequestAuthorizer<ListMyTenantsAuthorizer>();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    static async Task SeedMemberAsync(ServiceProvider provider, Uuid tenantId, Uuid userId)
    {
        await using var scope = provider.CreateAsyncScope();
        var member = new Member(tenantId, userId);
        Assert.True(member.Register().IsSuccess);
        await scope.ServiceProvider.GetRequiredService<IAggregateWriter>()
            .SaveAsync(member, new RequestDispatchContext(RequestActor.System));
    }

    static ClaimsPrincipal BdgrzActor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));

    sealed class FakeTenantDirectory(params Uuid[] activeTenants) : ITenantDirectory
    {
        public async IAsyncEnumerable<TenantId> GetActiveTenantsAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            foreach (var tenantId in activeTenants)
            {
                yield return new TenantId(tenantId.ToString());
            }

            await Task.CompletedTask;
        }

        public async IAsyncEnumerable<TenantLifecycleChange> WatchAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    sealed class FakeTenantMembershipDirectoryReader : ITenantMembershipDirectoryReader
    {
        public async ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId,
            CancellationToken ct = default) => await IsMemberAsync(tenantId, userId, ct)
            ? new TenantMembershipView(userId,
                Uuid.Parse(tenantId, System.Globalization.CultureInfo.InvariantCulture)) : null;

        public Dictionary<Uuid, List<Uuid>> Members { get; } = [];

        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(
                Members.TryGetValue(Uuid.Parse(tenantId, System.Globalization.CultureInfo.InvariantCulture), out var members) &&
                members.Contains(userId));

        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }

    sealed class FakeTenantDirectoryReader : ITenantDirectoryReader
    {
        public Dictionary<Uuid, TenantView> ById { get; } = [];

        public ValueTask<TenantView?> GetAsync(Uuid tenantId, CancellationToken ct = default) =>
            ValueTask.FromResult(ById.TryGetValue(tenantId, out var tenant) ? tenant : null);

        public ValueTask<Page<TenantView>> ListAsync(int limit, string? cursor,
            CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantView>([], null));
    }
}

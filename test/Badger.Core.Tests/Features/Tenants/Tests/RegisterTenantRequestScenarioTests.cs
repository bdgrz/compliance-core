using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Handlers;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

/// <summary>
///     Runs <see cref="RegisterTenant" /> through Portia's real composed lifecycle — this is what a
///     unit test against <see cref="RegisterTenantAuthorizer" /> or
///     <see cref="RegisterTenantSlugAvailabilityGuard" /> in isolation cannot show: that they are
///     actually wired to <see cref="RegisterTenant" />, and run in the right order.
/// </summary>
public sealed class RegisterTenantRequestScenarioTests
{
    [Fact]
    public async Task ShouldAuthorizeGuardAndHandleGivenAnAvailableSlug()
    {
        // Arrange
        await using var provider = BuildProvider();

        await RequestScenario.For(provider)
            .GivenActor(BdgrzActor())
            // Act
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme"), TestContext.Current.CancellationToken)
            // Assert
            .ExpectAuthorized()
            .ExpectGuardPassed<RegisterTenantSlugAvailabilityGuard>()
            .ExpectHandled()
            .ExpectSuccess();
    }

    [Fact]
    public async Task ShouldDenyGivenAnActorWithoutABdgrzIdentity()
    {
        // Arrange
        await using var provider = BuildProvider();

        await RequestScenario.For(provider)
            .GivenActor(RequestActor.Anonymous)
            // Act
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme"), TestContext.Current.CancellationToken)
            // Assert
            .ExpectDenied(RequestErrorKind.Unauthorized)
            .ExpectNotHandled();
    }

    [Fact]
    public async Task ShouldDenyUserGivenNoVerifiedEmail()
    {
        // Arrange
        await using var provider = BuildProvider(developerAuthentication: false);

        await RequestScenario.For(provider)
            .GivenActor(BdgrzActor())
            // Act
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme"), TestContext.Current.CancellationToken)
            // Assert
            .ExpectDenied(RequestErrorKind.Forbidden)
            .ExpectNotHandled();
    }

    [Fact]
    public async Task ShouldCreateTenantGivenVerifiedCreatorWithoutOperatorGrant()
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        await using var provider = BuildProvider(developerAuthentication: false,
            verifiedEmailOwner: creatorId);

        await RequestScenario.For(provider)
            .GivenActor(BdgrzActor(creatorId))
            // Act
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme", "Acme LLC"), TestContext.Current.CancellationToken)
            // Assert
            .ExpectAuthorized()
            .ExpectGuardPassed<RegisterTenantSlugAvailabilityGuard>()
            .ExpectHandled()
            .ExpectSuccess();
    }

    [Fact]
    public async Task ShouldRequireLegalNameAndRejectLegacyInvitationGivenProduction()
    {
        // Arrange
        var creatorId = Uuid.CreateVersion4();
        await using var provider = BuildProvider(developerAuthentication: false,
            verifiedEmailOwner: creatorId);
        var actor = BdgrzActor(creatorId);

        await RequestScenario.For(provider)
            .GivenActor(actor)
            // Act
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme"), TestContext.Current.CancellationToken)
            // Assert
            .ExpectAuthorized()
            .ExpectGuardPassed<RegisterTenantSlugAvailabilityGuard>()
            .ExpectHandled()
            .ExpectFailure();
        await RequestScenario.For(provider)
            .GivenActor(actor)
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme", "Acme LLC", "creator@example.com"), TestContext.Current.CancellationToken).ExpectAuthorized()
            .ExpectGuardPassed<RegisterTenantSlugAvailabilityGuard>()
            .ExpectHandled()
            .ExpectFailure();
        await RequestScenario.For(provider)
            .GivenActor(actor)
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme", "Acme LLC"), TestContext.Current.CancellationToken).ExpectAuthorized()
            .ExpectGuardPassed<RegisterTenantSlugAvailabilityGuard>()
            .ExpectHandled()
            .ExpectSuccess();
    }

    [Fact]
    public async Task ShouldShortCircuitAtTheGuardGivenAnOccupiedSlug()
    {
        // Arrange
        await using var provider = BuildProvider();
        await using (var seed = provider.CreateAsyncScope())
        {
            var reader = seed.ServiceProvider.GetRequiredService<IAggregateReader>();
            var writer = seed.ServiceProvider.GetRequiredService<IAggregateWriter>();
            var occupied = await reader.HydrateAsync(new TenantSlug("acme"), CancellationToken.None);
            _ = occupied.Register(Uuid.CreateVersion4());
            await writer.SaveAsync(occupied, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        }

        await RequestScenario.For(provider)
            .GivenActor(BdgrzActor())
            // Act
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme"), TestContext.Current.CancellationToken)
            // Assert
            .ExpectAuthorized()
            .ExpectGuardFailed<RegisterTenantSlugAvailabilityGuard>(RequestErrorKind.Conflict)
            .ExpectNotHandled();
    }

    [Fact]
    public async Task ShouldMakeCreatorAdministratorGivenDeveloperSelfServiceCreation()
    {
        // Arrange
        var creator = Uuid.CreateVersion4();
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var id = Uuid.CreateVersion4();
        var context = new RequestDispatchContext(BdgrzActor(creator), metadata: new RequestMetadata(id, id));

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>()
            .SendAsync(new RegisterTenant(id, "Company", "company"), context, TestContext.Current.CancellationToken);
        var tenant = await scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(new Tenant(id), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(tenant.WasRegisteredByCreator(creator));
        Assert.True(tenant.NeedsCreatorActivation);
        Assert.False(tenant.IsActive);
    }

    [Fact]
    public async Task ShouldRejectInvitedFirstAdministratorGivenDeveloperSelfServiceCreation()
    {
        // Arrange
        await using var provider = BuildProvider();

        // Act
        // Assert
        await RequestScenario.For(provider).GivenActor(BdgrzActor())
            .When(new RegisterTenant(Uuid.CreateVersion4(), "Company", "company", FirstAdministratorEmail: "other@example.test"), TestContext.Current.CancellationToken).ExpectAuthorized().ExpectGuardPassed<RegisterTenantSlugAvailabilityGuard>()
            .ExpectHandled().ExpectFailure();
    }

    [Fact]
    public async Task ShouldReplayOriginalCreationGivenSameRequestIdentity()
    {
        // Arrange
        var creator = Uuid.CreateVersion4();
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var id = Uuid.CreateVersion4();
        var context = new RequestDispatchContext(BdgrzActor(creator), metadata: new RequestMetadata(id, id));
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var request = new RegisterTenant(id, "Company", "company");

        // Act
        var first = await bus.SendAsync(request, context, TestContext.Current.CancellationToken);
        var exact = await bus.SendAsync(request, context, TestContext.Current.CancellationToken);
        var changed = await bus.SendAsync(request with { Name = "Other Company" }, context, TestContext.Current.CancellationToken);
        var tenant = await scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(new Tenant(id), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(first.IsSuccess);
        Assert.True(exact.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(1UL, tenant.Revision);
        Assert.True(tenant.WasRegisteredByCreator(creator));
    }

    static ServiceProvider BuildProvider(bool developerAuthentication = true,
        Uuid? verifiedEmailOwner = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton(new PlatformOperatorAuthority([], developerAuthentication));
        services.AddSingleton<IEmailAddressDirectoryReader>(new EmailDirectory(verifiedEmailOwner));
        services.AddPortia()
            .AddRequestHandler<RegisterTenantHandler>()
            .AddRequestAuthorizer<RegisterTenantAuthorizer>()
            .AddRequestGuard<RegisterTenantSlugAvailabilityGuard>();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    static ClaimsPrincipal BdgrzActor(Uuid? userId = null) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", (userId ?? Uuid.CreateVersion4()).ToString())],
        "BdgrzSession"));

    sealed class EmailDirectory(Uuid? verifiedOwner) : IEmailAddressDirectoryReader
    {
        public ValueTask<EmailAddressView?> GetAsync(string emailAddress,
            CancellationToken ct = default) => ValueTask.FromResult<EmailAddressView?>(
            verifiedOwner is { } owner && emailAddress == "creator@example.com"
                ? new EmailAddressView(owner, emailAddress, true)
                : null);

        public ValueTask<Page<EmailAddressView>> ListAsync(Uuid userId, int? limit,
            string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<EmailAddressView>(
                verifiedOwner is { } owner
                    ? [new EmailAddressView(owner, "creator@example.com", true)] : [], null));
    }
}

using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Services;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Reactors;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class TenantRegistrationInvitationTests
{
    [Fact]
    public async Task ShouldReuseFirstAdministratorInvitationIdGivenReplayedRegistration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var registered = new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme",
            FirstAdministratorEmail: "admin@example.com");
        var first = new ReactorScenario().Given(registered);
        var replay = new ReactorScenario().Given(registered);

        // Act
        await first.RunAsync<TenantRegistrationReactor>(builder =>
            builder.AddReactor<TenantRegistrationReactor>("TenantRegistration",
                EventStreamPattern.ForPattern("bdgrz", "tenants")), TestContext.Current.CancellationToken);
        await replay.RunAsync<TenantRegistrationReactor>(builder =>
            builder.AddReactor<TenantRegistrationReactor>("TenantRegistration",
                EventStreamPattern.ForPattern("bdgrz", "tenants")), TestContext.Current.CancellationToken);

        // Assert
        var firstInvitation = Assert.Single(first.SentRequests.OfType<InviteTenantMember>());
        var replayedInvitation = Assert.Single(replay.SentRequests.OfType<InviteTenantMember>());
        Assert.Equal(firstInvitation, replayedInvitation);
        Assert.Equal(TenantInvitationIds.FirstAdministratorOf(tenantId), firstInvitation.InvitationId);
        Assert.True(firstInvitation.Administrator);
        Assert.Equal("client_personnel", firstInvitation.Affiliation);
    }

    [Fact]
    public void ShouldDeriveDistinctIdsGivenDifferentTenantsAndPurposes()
    {
        // Arrange
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();

        // Act
        var firstAdministrator = TenantInvitationIds.FirstAdministratorOf(first);

        // Assert
        Assert.Equal(firstAdministrator, TenantInvitationIds.FirstAdministratorOf(first));
        Assert.NotEqual(firstAdministrator, TenantInvitationIds.FirstAdministratorOf(second));
        Assert.NotEqual(firstAdministrator, TenantInvitationIds.AcceptanceOf(first));
    }

    [Fact]
    public async Task ShouldInviteFirstAdministratorAsOperatorAndReplayExactlyGivenSystemReaction()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var owner = Uuid.CreateVersion4();
        await using (var scope = host.Provider.CreateAsyncScope())
        {
            var seeded = await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(
                new Tenant(host.TenantId), tenant => AggregateOutcome.CommitOnSuccess(
                    tenant.Register(owner, "Acme", "acme").IsSuccess ? Result.Success : Result.Failure(
                        new RequestError(RequestErrorKind.Validation, "The tenant must register."))),
                new RequestDispatchContext(RequestActor.System), CancellationToken.None);
            Assert.True(seeded.IsSuccess);
        }

        var invitationId = TenantInvitationIds.FirstAdministratorOf(host.TenantId);
        var request = new InviteTenantMember(invitationId, host.TenantId, "admin@example.com", "client_personnel", true);

        // Act
        var first = await HandleAsync(host, request);
        var retry = await HandleAsync(host, request);
        var invited = await host.InvitedAsync(invitationId);

        // Assert
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Single(await host.InvitationFactsAsync(invitationId));
        Assert.True(invited.Administrator);
        Assert.Equal(owner, invited.InvitedBy);
        Assert.Equal("system_process", invited.Operation.Actor.Kind);
    }

    [Fact]
    public async Task ShouldRejectInvitationGivenTenantIsNotRegistered()
    {
        // Arrange
        await using var host = new TenantInvitationHost();

        // Act
        var result = await HandleAsync(host, new InviteTenantMember(Uuid.CreateVersion4(), host.TenantId,
            "admin@example.com", "client_personnel", true));

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Empty(await host.MailboxFactsAsync("admin@example.com"));
    }

    static async Task<Result> HandleAsync(TenantInvitationHost host, InviteTenantMember request)
    {
        await using var scope = host.Provider.CreateAsyncScope();
        var handler = new InviteTenantMemberHandler(scope.ServiceProvider.GetRequiredService<TenantInvitationAdmission>(),
            scope.ServiceProvider.GetRequiredService<IAggregateReader>());
        return await handler.HandleAsync(new RequestContext<InviteTenantMember>(request, RequestActor.System),
            CancellationToken.None);
    }
}

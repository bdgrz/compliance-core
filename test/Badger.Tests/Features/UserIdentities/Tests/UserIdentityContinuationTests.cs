using System.Globalization;
using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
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
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Authorizers;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.Work.Authorizers;
using Badger.Features.Workforce.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.UserIdentities.Tests;

public sealed class UserIdentityContinuationTests
{
    [Fact]
    public async Task ShouldKeepAuthorityReplayConstantGivenRepeatedProfileObservations()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var identity = new UserIdentity("issuer", "busy-profile");
        Assert.True(identity.Register(Uuid.CreateVersion4(), null).IsSuccess);
        var context = Context(new ContinueWithOidcProvider(), AuthenticatedActor(
            new Claim("iss", "issuer"), new Claim("sub", "busy-profile")));
        await fixture.Repository.SaveAsync(identity, context, TestContext.Current.CancellationToken);

        // Act
        for (var index = 0; index < 128; index++)
        {
            identity = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);
            Assert.True(identity.ObserveAuthenticatedProfile("Observed name", DateTimeOffset.UtcNow).IsSuccess);
            await fixture.Repository.SaveAsync(identity, context, TestContext.Current.CancellationToken);
        }
        var authority = new List<DomainEventRecord>();
        await foreach (var record in fixture.Store.ReadAsync(identity.Stream, 0))
            authority.Add(record);
        identity = await fixture.Repository.HydrateAsync(new UserIdentity(identity.Id), TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(authority);
        Assert.IsType<UserIdentityRegistered>(authority[0].Event);
        Assert.Equal(1UL, identity.Version);
        Assert.Equal(1UL, identity.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldRetainProfileChangesGivenAuthenticatedOidcNameChangesOrDisappears()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var handler = new ContinueWithOidcProviderHandler(new UserIdentityContinuation(fixture.Repository));
        var names = new string?[] { "  Ada Lovelace  ", "Ada Byron", null };

        // Act
        foreach (var name in names)
        {
            var claims = new List<Claim>
            {
                new("iss", "https://issuer.example/"), new("sub", "profile-subject"),
            };
            if (name is not null)
                claims.Add(new Claim("name", name));
            var result = await handler.HandleAsync(Context(new ContinueWithOidcProvider(),
                AuthenticatedActor(claims.ToArray())), CancellationToken.None);
            Assert.True(result.IsSuccess);
        }
        var profileEvents = new List<UserIdentityProfileObserved>();
        await foreach (var record in fixture.Store.ReadAsync(
                           EventStreamPattern.ForPattern("bdgrz", "user-identities"),
                           EventCursor.Start, CancellationToken.None))
            if (record.Event is UserIdentityProfileObserved observed)
                profileEvents.Add(observed);

        // Assert
        Assert.Equal(3, profileEvents.Count);
        Assert.Equal(new string?[] { "Ada Lovelace", "Ada Byron", null },
            profileEvents.Select(ev => ev.DisplayName));
    }

    [Fact]
    public async Task ShouldProduceSameIdentityShapeGivenDeveloperAndOidcRegistration()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var continuation = new UserIdentityContinuation(fixture.Repository);
        var developerHandler = new ContinueWithDeveloperIdentityHandler(
            continuation,
            new DeveloperUserRegistration(true));
        var oidcHandler = new ContinueWithOidcProviderHandler(continuation);
        var developerContext = Context(
            new ContinueWithDeveloperIdentity("Person@Example.com"),
            new ClaimsPrincipal(new ClaimsIdentity()));
        var oidcContext = Context(
            new ContinueWithOidcProvider(),
            AuthenticatedActor(
                new Claim("iss", "https://issuer.example/"),
                new Claim("sub", "provider-subject"),
                new Claim("email", "Person@Example.com")));

        // Act
        var developer = await developerHandler.HandleAsync(developerContext, CancellationToken.None);
        var oidc = await oidcHandler.HandleAsync(oidcContext, CancellationToken.None);
        var developerIdentity = await fixture.Repository.HydrateAsync(
            new UserIdentity(
                DeveloperUserRegistration.Provider,
                Uuid.CreateVersion5(
                    DeveloperUserRegistration.IdentifierNamespaceId,
                    "person@example.com").ToString()),
            CancellationToken.None);
        var oidcIdentity = await fixture.Repository.HydrateAsync(
            new UserIdentity("https://issuer.example/", "provider-subject"),
            CancellationToken.None);
        var developerEventType = await ReadEventType(fixture.Store, developerIdentity.Stream);
        var oidcEventType = await ReadEventType(fixture.Store, oidcIdentity.Stream);

        // Assert
        Assert.True(developer.IsSuccess);
        Assert.True(oidc.IsSuccess);
        Assert.Equal("person@example.com", developer.Value.EmailAddress);
        Assert.Equal("person@example.com", oidc.Value.EmailAddress);
        Assert.NotEqual(Uuid.Empty, developer.Value.UserId);
        Assert.NotEqual(Uuid.Empty, oidc.Value.UserId);
        Assert.Equal(developerIdentity.Id, developer.Value.UserIdentityId);
        Assert.Equal(oidcIdentity.Id, oidc.Value.UserIdentityId);
        Assert.Equal(typeof(UserIdentityRegistered), developerEventType);
        Assert.Equal(developerEventType, oidcEventType);
    }

    [Fact]
    public async Task ShouldRegisterWithoutEmailGivenOidcProviderOmitsClaim()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var handler = new ContinueWithOidcProviderHandler(new UserIdentityContinuation(fixture.Repository));
        var context = Context(
            new ContinueWithOidcProvider(),
            AuthenticatedActor(
                new Claim("iss", "https://issuer.example/"),
                new Claim("sub", "no-email-subject")));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);
        var identity = await fixture.Repository.HydrateAsync(
            new UserIdentity("https://issuer.example/", "no-email-subject"),
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.EmailAddress);
        Assert.Equal(identity.Id, result.Value.UserIdentityId);
    }

    [Fact]
    public async Task ShouldKeepIdentitySeparateGivenExistingSessionAndNewIssuer()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var handler = new ContinueWithOidcProviderHandler(new UserIdentityContinuation(fixture.Repository));
        var existingUserId = Uuid.Parse(
            "a85d59b8-2f35-42b0-bc02-03085ad7d20f",
            CultureInfo.InvariantCulture);
        var externalIdentity = new ClaimsIdentity(
            new[]
            {
                new Claim("iss", "https://another-issuer.example/"),
                new Claim("sub", "linked-subject"),
            },
            "oidc");
        var sessionIdentity = new ClaimsIdentity(
            new[]
            {
                new Claim("iss", "bdgrz"),
                new Claim("sub", existingUserId.ToString()),
            },
            "BdgrzSession");
        var context = Context(
            new ContinueWithOidcProvider(),
            new ClaimsPrincipal(new[] { externalIdentity, sessionIdentity }));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotEqual(existingUserId, result.Value.UserId);
    }

    [Fact]
    public async Task ShouldRegisterThenAuthenticateGivenSameOidcProviderIdentity()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var handler = new ContinueWithOidcProviderHandler(new UserIdentityContinuation(fixture.Repository));
        var actor = AuthenticatedActor(
            new Claim("iss", "https://issuer.example/"),
            new Claim("sub", "returning-subject"),
            new Claim("email", "person@example.com"));

        // Act
        var registration = await handler.HandleAsync(
            Context(new ContinueWithOidcProvider(), actor),
            CancellationToken.None);
        var authentication = await handler.HandleAsync(
            Context(new ContinueWithOidcProvider(), actor),
            CancellationToken.None);
        var records = new List<DomainEventRecord>();
        await foreach (var record in fixture.Store.ReadAsync(
                           EventStreamPattern.ForPattern("bdgrz", "user-identities"),
                           EventCursor.Start,
                           CancellationToken.None))
        {
            records.Add(record);
        }

        // Assert
        Assert.True(registration.IsSuccess);
        Assert.True(authentication.IsSuccess);
        Assert.Equal(registration.Value.UserId, authentication.Value.UserId);
        Assert.Equal(
            ["UserIdentityRegistered", "UserIdentityProfileObserved", "UserIdentityAuthenticated",
                "UserIdentityProfileObserved"],
            records.Select(record => record.Event.GetType().Name));
        Assert.False(records[0].Event.Metadata.IsAudit);
        Assert.All(records.Skip(1), record => Assert.True(record.Event.Metadata.IsAudit));
    }

    [Fact]
    public async Task ShouldPreservePlatformUserGivenExplicitProviderLinkAndReplay()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var userId = Uuid.CreateVersion4();
        var handler = new LinkOidcProviderIdentityHandler(fixture.Repository);
        var actor = DualProofActor(userId, "https://second-issuer.example/", "subject-2");
        var context = Context(new LinkOidcProviderIdentity(), actor);

        // Act
        var first = await handler.HandleAsync(context, CancellationToken.None);
        var replayed = await handler.HandleAsync(context, CancellationToken.None);
        var identity = await fixture.Repository.HydrateAsync(
            new UserIdentity("https://second-issuer.example/", "subject-2"),
            CancellationToken.None);
        var events = new List<DomainEvent>();
        await foreach (var record in fixture.Store.ReadAsync(identity.Stream, 0,
                           CancellationToken.None))
            events.Add(record.Event);

        // Assert
        Assert.True(first.IsSuccess);
        Assert.True(replayed.IsSuccess);
        Assert.Equal(userId, first.Value.UserId);
        Assert.Equal(first.Value, replayed.Value);
        Assert.Single(events);
        Assert.IsType<UserIdentityRegistered>(events[0]);
    }

    [Fact]
    public async Task ShouldRejectProviderLinkGivenIdentityOwnedByAnotherUser()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var continuation = new UserIdentityContinuation(fixture.Repository);
        var providerActor = AuthenticatedActor(
            new Claim("iss", "https://issuer.example/"),
            new Claim("sub", "claimed-subject"));
        var existing = await new ContinueWithOidcProviderHandler(continuation).HandleAsync(
            Context(new ContinueWithOidcProvider(), providerActor), CancellationToken.None);
        Assert.True(existing.IsSuccess);
        var otherUserId = Uuid.CreateVersion4();
        var handler = new LinkOidcProviderIdentityHandler(fixture.Repository);

        // Act
        var result = await handler.HandleAsync(Context(new LinkOidcProviderIdentity(),
            DualProofActor(otherUserId, "https://issuer.example/", "claimed-subject")),
            CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error.Kind);
        var identity = await fixture.Repository.HydrateAsync(
            new UserIdentity("https://issuer.example/", "claimed-subject"),
            CancellationToken.None);
        var authenticated = identity.Authenticate();
        Assert.Equal(existing.Value.UserId, authenticated.Value.UserId);
    }

    [Fact]
    public async Task ShouldRejectProviderLinkGivenMissingAuthenticatedProof()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var handler = new LinkOidcProviderIdentityHandler(fixture.Repository);
        var authorizer = new LinkOidcProviderIdentityAuthorizer();
        var userId = Uuid.CreateVersion4();
        var oidcOnly = AuthenticatedActor(
            new Claim("iss", "https://issuer.example/"),
            new Claim("sub", "subject"));
        var sessionOnly = AuthenticatedActor(
            new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString()));
        var untrustedSession = new ClaimsPrincipal(new[]
        {
            new ClaimsIdentity(new[] { new Claim("iss", "bdgrz"),
                new Claim("sub", userId.ToString()) }),
            new ClaimsIdentity(new[] { new Claim("iss", "https://issuer.example/"),
                new Claim("sub", "subject") }, "oidc"),
        });

        // Act
        var actors = new[] { oidcOnly, sessionOnly, untrustedSession };
        foreach (var actor in actors)
        {
            var context = Context(new LinkOidcProviderIdentity(), actor);
            var authorization = await authorizer.AuthorizeAsync(context, CancellationToken.None);
            var result = await handler.HandleAsync(context, CancellationToken.None);

            // Assert
            Assert.False(authorization.IsSuccess);
            Assert.Equal(RequestErrorKind.Unauthorized, authorization.Error.Kind);
            Assert.False(result.IsSuccess);
            Assert.Equal(RequestErrorKind.Unauthorized, result.Error.Kind);
        }
    }

    static RequestContext<TRequest> Context<TRequest>(TRequest request, ClaimsPrincipal actor) =>
        new(request, actor);

    static ClaimsPrincipal AuthenticatedActor(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "oidc"));

    static ClaimsPrincipal DualProofActor(Uuid userId, string issuer, string subject) =>
        new(new[]
        {
            new ClaimsIdentity(new[] { new Claim("iss", issuer), new Claim("sub", subject) }, "oidc"),
            new ClaimsIdentity(new[] { new Claim("iss", "bdgrz"),
                new Claim("sub", userId.ToString()) }, "BdgrzSession"),
        });

    static async Task<Type> ReadEventType(
        IEventStore store,
        EventStreamAddress stream)
    {
        await foreach (var record in store.ReadAsync(stream, 0, CancellationToken.None))
        {
            return record.Event.GetType();
        }

        throw new Xunit.Sdk.XunitException("The identity registration event was not persisted.");
    }
}

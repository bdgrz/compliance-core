using System.Security.Claims;
using Bdgrz.Compliance.Features.UserIdentities.Aggregates;
using Bdgrz.Compliance.Features.UserIdentities.Authorizers;
using Bdgrz.Compliance.Features.UserIdentities.Commands;
using Bdgrz.Compliance.Features.UserIdentities.Events;
using Bdgrz.Compliance.Features.UserIdentities.Handlers;
using Bdgrz.Compliance.Features.UserIdentities.Models;
using Bdgrz.Compliance.Features.UserIdentities.Services;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;

public sealed class OidcIdentityProofSelectionTests
{
    const string Issuer = "https://provider.example/";
    const string Subject = "provider-subject";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldAttributeContinuationToProviderGivenOneSessionAndOneProviderInEitherOrder(bool sessionFirst)
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var user = Uuid.CreateVersion4();
        var principal = Principal(sessionFirst, Provider(), Session(user));
        var context = new RequestContext<ContinueWithOidcProvider>(new ContinueWithOidcProvider(), principal);
        var handler = new ContinueWithOidcProviderHandler(new UserIdentityContinuation(fixture.Repository));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);
        var events = await IdentityEventsAsync(fixture);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.NotEqual(user, result.Value.UserId);
        Assert.Contains(events, fact => fact is UserIdentityRegistered);
        Assert.Contains(events, fact => fact is UserIdentityProfileObserved);
        Assert.All(events, fact => Assert.Equal(new ActorAttribution(Subject, Issuer), fact.Metadata.Actor));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldLinkAndReplayWithSessionAttributionGivenOneProofOfEachKindInEitherOrder(bool sessionFirst)
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var user = Uuid.CreateVersion4();
        var principal = Principal(sessionFirst, Provider(), Session(user));
        var context = new RequestContext<LinkOidcProviderIdentity>(new LinkOidcProviderIdentity(), principal);
        var handler = new LinkOidcProviderIdentityHandler(fixture.Repository);
        var authorizer = new LinkOidcProviderIdentityAuthorizer();

        // Act
        var authorization = await authorizer.AuthorizeAsync(context, CancellationToken.None);
        var first = await handler.HandleAsync(context, CancellationToken.None);
        var replay = await handler.HandleAsync(context, CancellationToken.None);
        var events = await IdentityEventsAsync(fixture);
        var owner = await fixture.Repository.HydrateAsync(new UserIdentity(Issuer, Subject));

        // Assert
        Assert.True(authorization.IsSuccess, authorization.Error?.Message);
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(user, first.Value.UserId);
        Assert.Equal(first.Value, replay.Value);
        Assert.Equal(owner.Id, first.Value.UserIdentityId);
        var registration = Assert.IsType<UserIdentityRegistered>(Assert.Single(events));
        Assert.Equal(new ActorAttribution(user.ToString(), "bdgrz"), registration.Metadata.Actor);
    }

    [Theory]
    [InlineData("provider_same")]
    [InlineData("provider_other")]
    [InlineData("session_same")]
    [InlineData("session_other")]
    [InlineData("provider_sub")]
    [InlineData("provider_nameidentifier")]
    [InlineData("provider_iss")]
    [InlineData("provider_subject_issuer")]
    [InlineData("session_sub")]
    [InlineData("session_nameidentifier")]
    [InlineData("session_iss")]
    [InlineData("session_subject_issuer")]
    public async Task ShouldRefuseWithoutWritingGivenAmbiguousLinkProofs(string fault)
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var user = Uuid.CreateVersion4();
        var context = new RequestContext<LinkOidcProviderIdentity>(new LinkOidcProviderIdentity(),
            FaultedPrincipal(user, fault));
        var authorizer = new LinkOidcProviderIdentityAuthorizer();
        var handler = new LinkOidcProviderIdentityHandler(fixture.Repository);
        Result<AuthenticatedUserIdentity>? result = null;

        // Act
        var authorization = await authorizer.AuthorizeAsync(context, CancellationToken.None);
        var error = await Record.ExceptionAsync(async () =>
        {
            result = await handler.HandleAsync(context, CancellationToken.None);
        });
        var events = await IdentityEventsAsync(fixture);

        // Assert
        Assert.Empty(events);
        Assert.False(authorization.IsSuccess);
        Assert.Equal(RequestErrorKind.Unauthorized, authorization.Error.Kind);
        Assert.Null(error);
        Assert.True(result.HasValue);
        var refusal = result.GetValueOrDefault();
        Assert.False(refusal.IsSuccess);
        Assert.Equal(RequestErrorKind.Unauthorized, refusal.Error.Kind);
    }

    [Theory]
    [InlineData("provider_same")]
    [InlineData("provider_other")]
    [InlineData("provider_sub")]
    [InlineData("provider_nameidentifier")]
    [InlineData("provider_iss")]
    [InlineData("provider_subject_issuer")]
    public async Task ShouldRefuseWithoutWritingGivenAmbiguousContinuationProviderProof(string fault)
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var context = new RequestContext<ContinueWithOidcProvider>(new ContinueWithOidcProvider(),
            FaultedPrincipal(Uuid.CreateVersion4(), fault));
        var authorizer = new ContinueWithOidcProviderAuthorizer();
        var handler = new ContinueWithOidcProviderHandler(new UserIdentityContinuation(fixture.Repository));
        Result<AuthenticatedUserIdentity>? result = null;

        // Act
        var authorization = await authorizer.AuthorizeAsync(context, CancellationToken.None);
        var error = await Record.ExceptionAsync(async () =>
        {
            result = await handler.HandleAsync(context, CancellationToken.None);
        });
        var events = await IdentityEventsAsync(fixture);

        // Assert
        Assert.Empty(events);
        Assert.False(authorization.IsSuccess);
        Assert.Equal(RequestErrorKind.Unauthorized, authorization.Error.Kind);
        Assert.Null(error);
        Assert.True(result.HasValue);
        var refusal = result.GetValueOrDefault();
        Assert.False(refusal.IsSuccess);
        Assert.Equal(RequestErrorKind.Unauthorized, refusal.Error.Kind);
    }

    static ClaimsPrincipal FaultedPrincipal(Uuid user, string fault)
    {
        var provider = Provider();
        var session = Session(user);
        switch (fault)
        {
            case "provider_same":
                return new ClaimsPrincipal([provider, Provider(), session]);
            case "provider_other":
                return new ClaimsPrincipal([provider, Provider("https://other.example/", "other"), session]);
            case "session_same":
                return new ClaimsPrincipal([provider, session, Session(user)]);
            case "session_other":
                return new ClaimsPrincipal([provider, session, Session(Uuid.CreateVersion4())]);
            case "provider_sub":
                provider.AddClaim(Issued("sub", "other", Issuer));
                break;
            case "provider_nameidentifier":
                provider.AddClaim(Issued(ClaimTypes.NameIdentifier, "other", Issuer));
                break;
            case "provider_iss":
                provider.AddClaim(Issued("iss", "https://other.example/", Issuer));
                break;
            case "provider_subject_issuer":
                provider = Provider(subjectIssuer: "https://other.example/");
                break;
            case "session_sub":
                session.AddClaim(Issued("sub", Uuid.CreateVersion4().ToString(), "bdgrz"));
                break;
            case "session_nameidentifier":
                session.AddClaim(Issued(ClaimTypes.NameIdentifier, Uuid.CreateVersion4().ToString(), "bdgrz"));
                break;
            case "session_iss":
                session.AddClaim(Issued("iss", "https://other.example/", "bdgrz"));
                break;
            case "session_subject_issuer":
                session = Session(user, "https://other.example/");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(fault));
        }
        return new ClaimsPrincipal([provider, session]);
    }

    static ClaimsIdentity Provider(string issuer = Issuer, string subject = Subject, string? subjectIssuer = null) =>
        new([Issued("iss", issuer, issuer), Issued("sub", subject, subjectIssuer ?? issuer)], "oidc");

    static ClaimsIdentity Session(Uuid user, string subjectIssuer = "bdgrz") =>
        new([Issued("iss", "bdgrz", "bdgrz"), Issued("sub", user.ToString(), subjectIssuer)], "BdgrzSession");

    static Claim Issued(string type, string value, string issuer) => new(type, value, ClaimValueTypes.String, issuer);

    static ClaimsPrincipal Principal(bool sessionFirst, ClaimsIdentity provider, ClaimsIdentity session) =>
        new(sessionFirst ? [session, provider] : [provider, session]);

    static async Task<IReadOnlyList<DomainEvent>> IdentityEventsAsync(StoreFixture fixture)
    {
        var events = new List<DomainEvent>();
        await foreach (var record in fixture.Store.ReadAsync(EventStreamPattern.ForPattern("bdgrz", "user-identities"),
                           EventCursor.Start, CancellationToken.None))
            events.Add(record.Event);
        return events;
    }
}

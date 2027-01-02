using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Reactors;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.Features.UserIdentities.Tests;

public sealed class EmailReservationReactorTests
{
    [Fact]
    public async Task ShouldReserveEmailGivenUserRegistrationWithEmail()
    {
        // Arrange
        var owner = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(
            new UserIdentityRegistered(owner, "oidc", "subject", "person@example.com"));

        // Act
        await scenario.RunAsync<EmailReservationReactor>(builder =>
            builder.AddReactor<EmailReservationReactor>("EmailReservation",
                EventStreamPattern.ForPattern("bdgrz", "user-identities")), TestContext.Current.CancellationToken);

        // Assert
        var request = Assert.IsType<ReserveEmail>(Assert.Single(scenario.SentRequests));
        Assert.Equal(owner, request.UserId);
        Assert.Equal("person@example.com", request.EmailAddress);
    }

    [Fact]
    public async Task ShouldSkipReservationGivenRegistrationWithoutEmail()
    {
        // Arrange
        var scenario = new ReactorScenario().Given(
            new UserIdentityRegistered(Uuid.CreateVersion4(), "oidc", "subject", null));

        // Act
        await scenario.RunAsync<EmailReservationReactor>(builder =>
            builder.AddReactor<EmailReservationReactor>("EmailReservation",
                EventStreamPattern.ForPattern("bdgrz", "user-identities")), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(scenario.SentRequests);
    }

    [Fact]
    public async Task ShouldAllowLaterRegistrationsGivenOwnershipConflict()
    {
        // Arrange
        var scenario = new ReactorScenario()
            .Given(new UserIdentityRegistered(Uuid.CreateVersion4(), "oidc", "subject",
                "person@example.com"))
            .RespondTo<ReserveEmail>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The email address belongs to another user.")));

        // Act
        await scenario.RunAsync<EmailReservationReactor>(builder =>
            builder.AddReactor<EmailReservationReactor>("EmailReservation",
                EventStreamPattern.ForPattern("bdgrz", "user-identities")), TestContext.Current.CancellationToken);

        // Assert
        Assert.IsType<ReserveEmail>(Assert.Single(scenario.SentRequests));
    }

    [Fact]
    public async Task ShouldRemainRetryableGivenTransientAddressConflict()
    {
        // Arrange
        var scenario = new ReactorScenario()
            .Given(new UserIdentityRegistered(Uuid.CreateVersion4(), "oidc", "subject",
                "person@example.com"))
            .RespondTo<ReserveEmail>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The email address changed while it was read.", isTransient: true)));

        // Act
        var run = scenario.RunAsync<EmailReservationReactor>(builder =>
            builder.AddReactor<EmailReservationReactor>("EmailReservation",
                EventStreamPattern.ForPattern("bdgrz", "user-identities")), TestContext.Current.CancellationToken);

        // Assert
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(async () => await run);
        Assert.True(failure.Error!.IsTransient);
    }

    [Fact]
    public async Task ShouldRemainRetryableGivenDispatchFailure()
    {
        // Arrange
        var scenario = new ReactorScenario()
            .Given(new UserIdentityRegistered(Uuid.CreateVersion4(), "oidc", "subject",
                "person@example.com"))
            .RespondTo<ReserveEmail>(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Unexpected failure.")));

        // Act
        var run = scenario.RunAsync<EmailReservationReactor>(builder =>
            builder.AddReactor<EmailReservationReactor>("EmailReservation",
                EventStreamPattern.ForPattern("bdgrz", "user-identities")), TestContext.Current.CancellationToken);

        // Assert
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(async () => await run);
        Assert.Null(failure.InnerException);
        Assert.Equal(RequestErrorKind.Validation, failure.Error!.Kind);
    }
}

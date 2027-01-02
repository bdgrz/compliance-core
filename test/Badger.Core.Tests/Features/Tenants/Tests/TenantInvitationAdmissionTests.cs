using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessControl.Events;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Features.Work.Authorizers;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class TenantInvitationAdmissionTests
{
    const string Email = "member@example.com";

    [Fact]
    public async Task ShouldFreezeInvitationAndClaimMailboxGivenNewInvitation()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();

        // Act
        var result = await host.InviteMemberAsync(invitationId, Email);
        var invited = await host.InvitedAsync(invitationId);
        var mailbox = await host.MailboxAsync(Email);
        var token = await host.TokenOfAsync(invitationId);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(invitationId, invited.InvitationId);
        Assert.Equal(invitationId, invited.Operation.LogicalId);
        Assert.Equal(host.Inviter, invited.InvitedBy);
        Assert.Equal(BuiltInRbac.ComplianceManagementRole, invited.BuiltInRole);
        Assert.Equal(TenantInvitationHost.At.AddDays(7), invited.ExpiresAt);
        Assert.Equal(1, invited.MailboxGeneration);
        Assert.NotNull(invited.FirstResponse);
        Assert.Equal(invitationId, mailbox.Holder);
        Assert.Equal(1, mailbox.HolderGeneration);
        var serialized = JsonSerializer.Serialize(invited, ComplianceCoreJsonContext.Default.TenantMemberInvited);
        Assert.DoesNotContain(token, serialized, StringComparison.Ordinal);
        Assert.Contains(invited.TokenHash, serialized, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldRefuseInvitationGivenCurrentMembershipEpisode()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var userId = Uuid.CreateVersion4();
        await host.SeedCurrentMemberAsync(userId, Email);
        var invitationId = Uuid.CreateVersion4();

        // Act
        var result = await host.InviteMemberAsync(invitationId, Email);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(await host.InvitationFactsAsync(invitationId));
        Assert.Empty(await host.MailboxFactsAsync(Email));
    }

    [Fact]
    public async Task ShouldRefuseInvitationGivenSuspendedMembershipEpisode()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var userId = Uuid.CreateVersion4();
        await host.SeedCurrentMemberAsync(userId, Email);
        await host.SuspendCurrentMemberAsync(userId);
        var invitationId = Uuid.CreateVersion4();

        // Act
        var result = await host.InviteMemberAsync(invitationId, Email);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(await host.InvitationFactsAsync(invitationId));
        Assert.Empty(await host.MailboxFactsAsync(Email));
    }

    [Fact]
    public async Task ShouldRefuseAcceptanceGivenMemberBecameLiveAfterInvitation()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        await host.SeedCurrentMemberAsync(userId, Email);

        // Act
        var result = await host.AcceptAsync(invitationId, Email, token, userId);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty((await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAccepted>());
        Assert.Empty((await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAcceptanceStarted>());
        Assert.Equal(invitationId, (await host.MailboxAsync(Email)).Holder);
    }

    [Fact]
    public async Task ShouldRefuseAcceptanceGivenMemberBecomesLiveAfterAdmissionRead()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);

        // Act
        var result = await host.AcceptAsync(invitationId, Email, token, userId,
            afterMemberAdmissionRead: () => host.SeedCurrentMemberAsync(userId, Email));
        var invitationFacts = await host.InvitationFactsAsync(invitationId);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(invitationFacts.OfType<TenantInvitationAccepted>());
        Assert.Single(invitationFacts.OfType<TenantInvitationAcceptanceStarted>());
        var refusal = Assert.Single(invitationFacts.OfType<TenantInvitationAcceptanceRefused>());
        Assert.Equal(userId, refusal.UserId);
        Assert.Equal(TenantInvitation.MemberLiveEpisodeReason, refusal.Reason);
        Assert.Equal(Uuid.Empty, (await host.MailboxAsync(Email)).Holder);
        var retry = await host.AcceptAsync(invitationId, Email, token, userId);
        Assert.Equal(RequestErrorKind.Conflict, retry.Error?.Kind);
        Assert.Single((await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAcceptanceRefused>());
    }

    [Fact]
    public async Task ShouldResumeAcceptanceGivenMemberCommittedBeforeInvitationAcceptance()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        Assert.True((await host.StartAcceptanceAsync(invitationId, Email, token, userId)).IsSuccess);
        var started = Assert.Single((await host.InvitationFactsAsync(invitationId))
            .OfType<TenantInvitationAcceptanceStarted>());
        Assert.True((await host.RegisterReservedMemberAsync(invitationId, userId)).IsSuccess);
        host.Clock.Advance(TenantInvitation.Lifetime + TimeSpan.FromHours(1));

        // Act
        var result = await host.AcceptAsync(invitationId, Email, token, userId);
        var invitationFacts = await host.InvitationFactsAsync(invitationId);
        var accepted = Assert.Single(invitationFacts.OfType<TenantInvitationAccepted>());
        var registered = Assert.Single((await host.MemberFactsAsync(userId)).OfType<MemberRegistered>());

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(started.StartedAt, accepted.AcceptedAt);
        Assert.Equal(TenantInvitation.AcceptanceWithReservationVersion, accepted.Metadata.AggregateVersion);
        Assert.Equal(TenantInvitationIds.MemberRegistrationOf(invitationId, host.TenantId, userId),
            registered.Operation.LogicalId);
        Assert.Equal("system", registered.Operation.Actor.Id);
        Assert.Single(invitationFacts.OfType<TenantInvitationAcceptanceStarted>());
        Assert.Equal(Uuid.Empty, (await host.MailboxAsync(Email)).Holder);
    }

    [Fact]
    public async Task ShouldKeepAcceptanceReservedGivenAnotherUserRetriesBeforeMemberAdmission()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var reservedUserId = Uuid.CreateVersion4();
        var otherUserId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        Assert.True((await host.StartAcceptanceAsync(invitationId, Email, token, reservedUserId)).IsSuccess);

        // Act
        var result = await host.AcceptAsync(invitationId, Email, token, otherUserId);
        var invitationFacts = await host.InvitationFactsAsync(invitationId);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(reservedUserId,
            Assert.Single(invitationFacts.OfType<TenantInvitationAcceptanceStarted>()).UserId);
        Assert.Empty(invitationFacts.OfType<TenantInvitationAccepted>());
        Assert.Empty(await host.MemberFactsAsync(otherUserId));
    }

    [Fact]
    public async Task ShouldCommitOneAcceptanceGivenCompetingUsersAppendAtTheSameTime()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var firstUserId = Uuid.CreateVersion4();
        var secondUserId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        var arrivals = 0;
        var bothRead = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task HoldUntilBothAdmissionReadsFinish()
        {
            if (Interlocked.Increment(ref arrivals) == 2)
                bothRead.TrySetResult(true);
            await bothRead.Task;
        }

        // Act
        var results = await Task.WhenAll(
            host.AcceptAsync(invitationId, Email, token, firstUserId,
                afterMemberAdmissionRead: HoldUntilBothAdmissionReadsFinish),
            host.AcceptAsync(invitationId, Email, token, secondUserId,
                afterMemberAdmissionRead: HoldUntilBothAdmissionReadsFinish));
        var invitationFacts = await host.InvitationFactsAsync(invitationId);
        var accepted = Assert.Single(invitationFacts.OfType<TenantInvitationAccepted>());
        var winner = results[0].IsSuccess ? firstUserId : secondUserId;

        // Assert
        Assert.Single(results, result => result.IsSuccess);
        Assert.Single(results, result => result.Error?.Kind == RequestErrorKind.Conflict);
        Assert.Equal(winner, accepted.UserId);
        Assert.Single(invitationFacts.OfType<TenantInvitationAcceptanceStarted>());
        Assert.Single((await host.MemberFactsAsync(winner)).OfType<MemberRegistered>());
        Assert.Empty(await host.MemberFactsAsync(winner == firstUserId ? secondUserId : firstUserId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldResolveCommittedAcceptanceGivenCompetitorFinishesAfterAdmissionRead(bool sameUser)
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var winner = Uuid.CreateVersion4();
        var caller = sameUser ? winner : Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        Result competing = default;

        // Act
        var result = await host.AcceptAsync(invitationId, Email, token, caller,
            afterMemberAdmissionRead: async () =>
                competing = await host.AcceptAsync(invitationId, Email, token, winner));
        var invitationFacts = await host.InvitationFactsAsync(invitationId);

        // Assert
        Assert.True(competing.IsSuccess, competing.Error?.Message);
        Assert.Equal(sameUser, result.IsSuccess);
        Assert.Equal(sameUser ? (RequestErrorKind?)null : RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(winner, Assert.Single(invitationFacts.OfType<TenantInvitationAccepted>()).UserId);
        Assert.Single(invitationFacts.OfType<TenantInvitationAcceptanceStarted>());
        Assert.Single((await host.MemberFactsAsync(winner)).OfType<MemberRegistered>());
        if (!sameUser)
            Assert.Empty(await host.MemberFactsAsync(caller));
        Assert.Equal(Uuid.Empty, (await host.MailboxAsync(Email)).Holder);
    }

    [Fact]
    public async Task ShouldAdmitOnlyOneLiveEpisodeGivenCrossInvitationAcceptanceRace()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var userId = Uuid.CreateVersion4();
        var firstEmail = "first.member@example.com";
        var secondEmail = "second.member@example.com";
        var firstInvitationId = Uuid.CreateVersion4();
        var secondInvitationId = Uuid.CreateVersion4();
        await host.ReserveEmailAddressAsync(userId, firstEmail);
        await host.ReserveEmailAddressAsync(userId, secondEmail);
        Assert.True((await host.InviteMemberAsync(firstInvitationId, firstEmail)).IsSuccess);
        Assert.True((await host.InviteMemberAsync(secondInvitationId, secondEmail)).IsSuccess);
        var firstToken = await host.TokenOfAsync(firstInvitationId);
        var secondToken = await host.TokenOfAsync(secondInvitationId);
        var arrivals = 0;
        var bothRead = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task HoldUntilBothAdmissionReadsFinish()
        {
            if (Interlocked.Increment(ref arrivals) == 2)
                bothRead.TrySetResult(true);
            await bothRead.Task;
        }

        // Act
        var results = await Task.WhenAll(
            host.AcceptAsync(firstInvitationId, firstEmail, firstToken, userId,
                afterMemberAdmissionRead: HoldUntilBothAdmissionReadsFinish),
            host.AcceptAsync(secondInvitationId, secondEmail, secondToken, userId,
                afterMemberAdmissionRead: HoldUntilBothAdmissionReadsFinish));
        var winningIndex = results[0].IsSuccess ? 0 : 1;
        var losingInvitationId = winningIndex == 0 ? secondInvitationId : firstInvitationId;
        var losingEmail = winningIndex == 0 ? secondEmail : firstEmail;
        var losingToken = winningIndex == 0 ? secondToken : firstToken;
        var retry = await host.AcceptAsync(losingInvitationId, losingEmail, losingToken, userId);

        // Assert
        Assert.Single(results, result => result.IsSuccess);
        Assert.Single(results, result => result.Error?.Kind == RequestErrorKind.Conflict);
        Assert.Equal(RequestErrorKind.Conflict, retry.Error?.Kind);
        Assert.Single((await host.InvitationFactsAsync(firstInvitationId)).OfType<TenantInvitationAccepted>()
            .Concat((await host.InvitationFactsAsync(secondInvitationId)).OfType<TenantInvitationAccepted>()));
        Assert.Single((await host.InvitationFactsAsync(losingInvitationId)).OfType<TenantInvitationAcceptanceRefused>());
        Assert.Single((await host.MemberFactsAsync(userId)).OfType<MemberRegistered>());
    }

    [Fact]
    public async Task ShouldRefuseAcceptanceGivenMemberBecameSuspendedAfterInvitation()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        await host.SeedCurrentMemberAsync(userId, Email);
        await host.SuspendCurrentMemberAsync(userId);

        // Act
        var result = await host.AcceptAsync(invitationId, Email, token, userId);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty((await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAccepted>());
        Assert.Empty((await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAcceptanceStarted>());
        Assert.Equal(invitationId, (await host.MailboxAsync(Email)).Holder);
    }

    [Fact]
    public async Task ShouldAppendNothingGivenExactInvitationRetry()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        host.Clock.Advance(TimeSpan.FromHours(3));

        // Act
        var retry = await host.InviteMemberAsync(invitationId, Email);

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.Single(await host.InvitationFactsAsync(invitationId));
        Assert.Single(await host.MailboxFactsAsync(Email));
    }

    [Theory]
    [InlineData("email")]
    [InlineData("role")]
    [InlineData("actor")]
    public async Task ShouldConflictGivenSameInvitationIdWithChangedRecipientPurposeOrActor(string change)
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);

        // Act
        var result = change switch
        {
            "email" => await host.InviteMemberAsync(invitationId, "other@example.com"),
            "role" => await host.InviteMemberAsync(invitationId, Email, BuiltInRbac.ComplianceParticipationRole),
            _ => await host.InviteMemberAsync(invitationId, Email, inviter: Uuid.CreateVersion4()),
        };

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Single(await host.InvitationFactsAsync(invitationId));
        Assert.Empty(await host.MailboxFactsAsync("other@example.com"));
    }

    [Fact]
    public async Task ShouldYieldOneClaimWinnerGivenConcurrentInvitationIdsForTheSameMailbox()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var ids = Enumerable.Range(0, 6).Select(_ => Uuid.CreateVersion4()).ToArray();

        // Act
        var results = await Task.WhenAll(ids.Select(id => Task.Run(() => host.InviteMemberAsync(id, Email))));
        var mailbox = await host.MailboxAsync(Email);

        // Assert
        var winners = ids.Zip(results).Where(pair => pair.Second.IsSuccess).Select(pair => pair.First).ToArray();
        var winner = Assert.Single(winners);
        Assert.All(results.Where(result => !result.IsSuccess),
            result => Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind));
        Assert.Equal(winner, mailbox.Holder);
        Assert.Single(await host.MailboxFactsAsync(Email));
        foreach (var id in ids.Where(id => id != winner))
            Assert.Empty(await host.InvitationFactsAsync(id));
    }

    [Fact]
    public async Task ShouldConflictGivenSecondPendingInvitationForTheMailbox()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        Assert.True((await host.InviteMemberAsync(Uuid.CreateVersion4(), Email)).IsSuccess);
        var second = Uuid.CreateVersion4();

        // Act
        var result = await host.InviteMemberAsync(second, Email);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(await host.InvitationFactsAsync(second));
    }

    [Fact]
    public async Task ShouldClaimNextGenerationGivenPriorInvitationExpired()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(first, Email)).IsSuccess);
        host.Clock.Advance(TenantInvitation.Lifetime + TimeSpan.FromMinutes(1));

        // Act
        var result = await host.InviteMemberAsync(second, Email);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(2, (await host.InvitedAsync(second)).MailboxGeneration);
        Assert.Equal(second, (await host.MailboxAsync(Email)).Holder);
        Assert.Equal(TenantInvitationMailboxClaim.SupersededReason,
            (await host.MailboxFactsAsync(Email)).OfType<TenantInvitationMailboxReleased>().Single().Reason);
    }

    [Fact]
    public async Task ShouldReleaseClaimAndAllowLaterInvitationGivenAcceptance()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(first, Email)).IsSuccess);
        var accepted = await host.AcceptAsync(first, Email, await host.TokenOfAsync(first), userId);

        // Act
        var afterAcceptance = await host.MailboxAsync(Email);
        var later = await host.InviteMemberAsync(second, Email);

        // Assert
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        Assert.Equal(Uuid.Empty, afterAcceptance.Holder);
        Assert.True(later.IsSuccess, later.Error?.Message);
        Assert.Equal(2, (await host.InvitedAsync(second)).MailboxGeneration);
        Assert.Equal([TenantInvitationMailboxClaim.AcceptedReason],
            (await host.MailboxFactsAsync(Email)).OfType<TenantInvitationMailboxReleased>().Select(fact => fact.Reason));
    }

    [Fact]
    public async Task ShouldReplayOriginalAcceptanceGivenExactAcceptAfterExpiry()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        Assert.True((await host.AcceptAsync(invitationId, Email, token, userId)).IsSuccess);
        host.Clock.Advance(TimeSpan.FromDays(30));

        // Act
        var retry = await host.AcceptAsync(invitationId, Email, token, userId);
        var fresh = await host.AcceptAsync(Uuid.CreateVersion4(), Email, token, userId);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.False(fresh.IsSuccess);
        Assert.Single((await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAccepted>());
    }

    [Fact]
    public async Task ShouldRejectAcceptanceGivenInvitationExpiredBeforeFirstAcceptance()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        host.Clock.Advance(TenantInvitation.Lifetime);

        // Act
        var result = await host.AcceptAsync(invitationId, Email, token, Uuid.CreateVersion4());

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
        Assert.Empty((await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAccepted>());
        Assert.Equal(invitationId, (await host.MailboxAsync(Email)).Holder);
    }

    [Fact]
    public async Task ShouldConflictGivenAcceptanceByAnotherUser()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        Assert.True((await host.AcceptAsync(invitationId, Email, token, Uuid.CreateVersion4())).IsSuccess);

        // Act
        var other = await host.AcceptAsync(invitationId, Email, token, Uuid.CreateVersion4());

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, other.Error?.Kind);
        Assert.Single((await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAccepted>());
    }

    [Fact]
    public async Task ShouldConflictGivenSameAcceptanceWithChangedRecipient()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(invitationId, Email)).IsSuccess);
        var token = await host.TokenOfAsync(invitationId);
        Assert.True((await host.AcceptAsync(invitationId, Email, token, userId)).IsSuccess);

        // Act
        var changed = await host.AcceptAsync(invitationId, "other@example.com", token, userId);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRejectGivenTokenOfAnotherInvitationOrUnknownInvitation()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(first, Email)).IsSuccess);
        Assert.True((await host.InviteMemberAsync(second, "second@example.com")).IsSuccess);
        var secondToken = await host.TokenOfAsync(second);

        // Act
        var mismatched = await host.AcceptAsync(first, Email, secondToken, Uuid.CreateVersion4());
        var unknown = await host.AcceptAsync(Uuid.CreateVersion4(), Email, secondToken, Uuid.CreateVersion4());
        var wrongTenant = await host.AcceptAsync(first, Email, await host.TokenOfAsync(first), Uuid.CreateVersion4(),
            Uuid.CreateVersion4());

        // Assert
        Assert.Equal(RequestErrorKind.Validation, mismatched.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, unknown.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, wrongTenant.Error?.Kind);
        Assert.Empty((await host.InvitationFactsAsync(first)).OfType<TenantInvitationAccepted>());
        Assert.Empty((await host.InvitationFactsAsync(second)).OfType<TenantInvitationAccepted>());
    }

    [Fact]
    public async Task ShouldLeaveLaterGenerationHeldGivenLateRetryOfOldAcceptance()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        Assert.True((await host.InviteMemberAsync(first, Email)).IsSuccess);
        var token = await host.TokenOfAsync(first);
        Assert.True((await host.AcceptAsync(first, Email, token, userId)).IsSuccess);
        Assert.True((await host.InviteMemberAsync(second, Email)).IsSuccess);

        // Act
        var lateRetry = await host.AcceptAsync(first, Email, token, userId);
        var mailbox = await host.MailboxAsync(Email);

        // Assert
        Assert.True(lateRetry.IsSuccess);
        Assert.Equal(second, mailbox.Holder);
        Assert.Equal(2, mailbox.HolderGeneration);
    }

    [Fact]
    public async Task ShouldContinueGivenRetryOfInvitationWhoseClaimWasAcquiredBeforeItsFact()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var invitationId = Uuid.CreateVersion4();
        await using (var scope = host.Provider.CreateAsyncScope())
        {
            var claimed = await scope.ServiceProvider.GetRequiredService<TenantInvitationMailboxes>().AcquireAsync(
                new RequestDispatchContext(RequestActor.System), host.TenantId, Email, invitationId, CancellationToken.None);
            Assert.Equal(1, claimed.Value);
        }

        // Act
        var other = await host.InviteMemberAsync(Uuid.CreateVersion4(), Email);
        var retry = await host.InviteMemberAsync(invitationId, Email);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, other.Error?.Kind);
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(1, (await host.InvitedAsync(invitationId)).MailboxGeneration);
        Assert.Single(await host.MailboxFactsAsync(Email));
    }

    [Fact]
    public async Task ShouldSupersedeClaimGivenInvitationWasNeverPublishedWithinLease()
    {
        // Arrange
        await using var host = new TenantInvitationHost();
        var abandoned = Uuid.CreateVersion4();
        var next = Uuid.CreateVersion4();
        await using (var scope = host.Provider.CreateAsyncScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<TenantInvitationMailboxes>().AcquireAsync(
                new RequestDispatchContext(RequestActor.System), host.TenantId, Email, abandoned,
                CancellationToken.None)).IsSuccess);
        host.Clock.Advance(TenantInvitationMailboxes.UnpublishedLease + TimeSpan.FromSeconds(1));

        // Act
        var result = await host.InviteMemberAsync(next, Email);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(next, (await host.MailboxAsync(Email)).Holder);
    }

    [Fact]
    public async Task ShouldNotClaimMailboxGivenInvalidTerms()
    {
        // Arrange
        await using var host = new TenantInvitationHost();

        // Act
        var badRole = await host.InviteMemberAsync(Uuid.CreateVersion4(), Email, "unknown_role");
        var badEmail = await host.InviteMemberAsync(Uuid.CreateVersion4(), "not-an-email");

        // Assert
        Assert.Equal(RequestErrorKind.Validation, badRole.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, badEmail.Error?.Kind);
        Assert.Empty(await host.MailboxFactsAsync(Email));
    }

    [Fact]
    public async Task ShouldFreezeGuestScopeManifestGivenGuestInvitationAndAcceptance()
    {
        // Arrange
        var programs = new[] { Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4() };
        await using var host = new TenantInvitationHost(programs: programs);
        var invitationId = Uuid.CreateVersion4();
        var expiresOn = DateOnly.FromDateTime(TenantInvitationHost.At.UtcDateTime).AddDays(30);
        var ordered = programs.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray();

        // Act
        var invited = await host.InviteGuestAsync(invitationId, "guest@example.com", programs, expiresOn);
        var fact = await host.InvitedAsync(invitationId);
        var accepted = await host.AcceptAsync(invitationId, "guest@example.com", await host.TokenOfAsync(invitationId),
            Uuid.CreateVersion4());
        var acceptedFact = (await host.InvitationFactsAsync(invitationId)).OfType<TenantInvitationAccepted>().Single();
        var offeredScope = await host.Content.ReadJsonAsync<IReadOnlyList<Uuid>>(host.TenantId.ToString(),
            fact.GuestProgramIdsManifest!, TestContext.Current.CancellationToken);
        var acceptedScope = await host.Content.ReadJsonAsync<IReadOnlyList<Uuid>>(host.TenantId.ToString(),
            acceptedFact.GuestProgramIdsManifest!, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(invited.IsSuccess, invited.Error?.Message);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        Assert.Equal(ordered, offeredScope);
        Assert.Equal(ordered, acceptedScope);
        Assert.Equal("TenantMemberInvited.GuestProgramIdsManifest.v1", fact.GuestProgramIdsManifest!.Schema);
        Assert.Equal("TenantInvitationAccepted.GuestProgramIdsManifest.v1", acceptedFact.GuestProgramIdsManifest!.Schema);
        Assert.Equal(expiresOn, acceptedFact.GuestExpiresOn);
    }

    [Fact]
    public async Task ShouldConflictGivenSameGuestInvitationIdWithChangedScopeOrExpiry()
    {
        // Arrange
        var programs = new[] { Uuid.CreateVersion4(), Uuid.CreateVersion4() };
        await using var host = new TenantInvitationHost(programs: programs);
        var invitationId = Uuid.CreateVersion4();
        var expiresOn = DateOnly.FromDateTime(TenantInvitationHost.At.UtcDateTime).AddDays(30);
        Assert.True((await host.InviteGuestAsync(invitationId, "guest@example.com", programs, expiresOn)).IsSuccess);

        // Act
        var reordered = await host.InviteGuestAsync(invitationId, "guest@example.com", [programs[1], programs[0]], expiresOn);
        var narrowed = await host.InviteGuestAsync(invitationId, "guest@example.com", [programs[0]], expiresOn);
        var extended = await host.InviteGuestAsync(invitationId, "guest@example.com", programs, expiresOn.AddDays(1));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, narrowed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, extended.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, reordered.Error?.Kind);
        Assert.Single(await host.InvitationFactsAsync(invitationId));
    }

    [Fact]
    public async Task ShouldRejectGuestInvitationGivenProgramOutsideTenant()
    {
        // Arrange
        await using var host = new TenantInvitationHost(programs: [Uuid.CreateVersion4()]);

        // Act
        var result = await host.InviteGuestAsync(Uuid.CreateVersion4(), "guest@example.com", [Uuid.CreateVersion4()],
            DateOnly.FromDateTime(TenantInvitationHost.At.UtcDateTime).AddDays(30));

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Empty(await host.MailboxFactsAsync("guest@example.com"));
    }
}

using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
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
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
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
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.UserIdentities.Queries;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.Features.UserIdentities.Tests;

/// <summary>The two public identity recovery commands: admission on the email address and the frozen acknowledgment.</summary>
public sealed class IdentityRecoveryHandlerTests
{
    [Fact]
    public async Task ShouldReturnSameSuccessGivenUnknownOrUnverifiedAddress()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        const string unverifiedEmail = "unverified@example.com";
        await host.SeedAsync(new EmailAddress(unverifiedEmail), address => address.Reserve(Uuid.CreateVersion4()));

        // Act
        var unknown = await host.StartAsync(Uuid.CreateVersion4(), "unknown@example.com");
        var unverified = await host.StartAsync(Uuid.CreateVersion4(), unverifiedEmail);
        var persisted = await host.AddressAsync(unverifiedEmail);

        // Assert
        Assert.Equal(unknown.IsSuccess, unverified.IsSuccess);
        Assert.True(unknown.IsSuccess);
        Assert.Null(persisted.CurrentRecoveryChallengeId);
    }

    [Fact]
    public async Task ShouldIssueOnceGivenExactStartRetryAndOutstandingChallenge()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challengeId = Uuid.CreateVersion4();

        // Act
        var started = await host.StartAsync(challengeId);
        var retry = await host.StartAsync(challengeId);
        var another = await host.StartAsync(Uuid.CreateVersion4());
        var facts = await host.FactsAsync(new EmailAddress(account.Email).Stream);

        // Assert
        Assert.True(started.IsSuccess);
        Assert.True(retry.IsSuccess);
        Assert.True(another.IsSuccess);
        var issued = Assert.Single(facts.OfType<IdentityRecoveryChallengeIssued>());
        Assert.Equal(challengeId, issued.ChallengeId);
        Assert.Equal(challengeId, issued.Operation.LogicalId);
        Assert.Equal("StartIdentityRecovery", issued.Operation.CommandKind);
        Assert.NotNull(issued.FirstResponse);
    }

    [Fact]
    public async Task ShouldIssueAnotherChallengeGivenTheOutstandingOneFailedDeliveryDefinitively()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var first = Uuid.CreateVersion4();
        Assert.True((await host.StartAsync(first)).IsSuccess);
        var attempt = (await host.Ledger.OpenAttemptAsync(first, EmailChallengeDeliveryIntent.Recovery,
            host.Clock.GetUtcNow(), TestContext.Current.CancellationToken)).Latest!;
        await host.Ledger.RecordOutcomeAsync(first, attempt.AttemptId, EmailChallengeFailureCertainty.DefinitePermanent,
            "smtp_permanent_rejection", Uuid.CreateVersion4(), host.Clock.GetUtcNow(), TestContext.Current.CancellationToken);

        // Act
        var second = Uuid.CreateVersion4();
        var reissued = await host.StartAsync(second);
        var facts = await host.FactsAsync(new EmailAddress(account.Email).Stream);

        // Assert
        Assert.True(reissued.IsSuccess);
        Assert.Equal([first, second], facts.OfType<IdentityRecoveryChallengeIssued>().Select(issued => issued.ChallengeId));
    }

    [Fact]
    public async Task ShouldKeepTheOutstandingChallengeGivenDeliveryStillPendingOrUnknown()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var first = Uuid.CreateVersion4();
        Assert.True((await host.StartAsync(first)).IsSuccess);
        var attempt = (await host.Ledger.OpenAttemptAsync(first, EmailChallengeDeliveryIntent.Recovery,
            host.Clock.GetUtcNow(), TestContext.Current.CancellationToken)).Latest!;
        await host.Ledger.RecordOutcomeAsync(first, attempt.AttemptId, EmailChallengeFailureCertainty.Unknown,
            "transport_ambiguous", Uuid.CreateVersion4(), host.Clock.GetUtcNow(), TestContext.Current.CancellationToken);

        // Act
        var another = await host.StartAsync(Uuid.CreateVersion4());
        var facts = await host.FactsAsync(new EmailAddress(account.Email).Stream);

        // Assert
        Assert.True(another.IsSuccess);
        Assert.Equal(first, Assert.Single(facts.OfType<IdentityRecoveryChallengeIssued>()).ChallengeId);
    }

    [Fact]
    public async Task ShouldRejectStartGivenEmptyChallengeIdentity()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        await host.SeedAccountAsync();

        // Act
        var result = await host.StartAsync(Uuid.Empty);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error.Kind);
    }

    [Fact]
    public async Task ShouldClaimChallengeAndAcknowledgeGivenBothProofs()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challengeId = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challengeId);

        // Act
        var completed = await host.CompleteAsync(account, challengeId, token);
        var facts = await host.FactsAsync(new EmailAddress(account.Email).Stream);

        // Assert
        Assert.True(completed.IsSuccess);
        Assert.Equal(challengeId, completed.Value.OperationId);
        var claimed = Assert.Single(facts.OfType<IdentityRecoveryChallengeClaimed>());
        Assert.Equal(account.UserId, claimed.UserId);
        Assert.Equal(account.OldIdentityId, claimed.OldIdentityId);
        Assert.Equal(UserIdentity.GetIdentityId(IdentityRecoveryHost.NewProvider, "new-subject"),
            claimed.ReplacementIdentityId);
        Assert.Equal(challengeId, claimed.Operation.LogicalId);
        Assert.Equal("CompleteIdentityRecovery", claimed.Operation.CommandKind);
        Assert.Equal(account.UserId.ToString(), claimed.OriginalActor.Id);
        var intent = await host.IntentAsync(account);
        Assert.Equal(account.UserId, intent.AccountId);
        Assert.Equal(IdentityRecoveryHost.OldProvider, intent.OldProvider);
        Assert.Equal("old-subject", intent.OldSubject);
        Assert.Equal(IdentityRecoveryHost.NewProvider, intent.ReplacementProvider);
        Assert.Equal("new-subject", intent.ReplacementSubject);
    }

    [Fact]
    public async Task ShouldReplayTheFrozenAcknowledgmentGivenExactRetryAfterExpiryAndCompletion()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challengeId = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challengeId);
        var first = await host.CompleteAsync(account, challengeId, token);
        var driven = await host.DriveAsync(account);

        // Act
        var retry = await host.CompleteAsync(account, challengeId, token);
        var facts = await host.FactsAsync(new EmailAddress(account.Email).Stream);

        // Assert
        Assert.True(first.IsSuccess);
        Assert.Equal(Badger.Features.Processes.Processes.ProcessState.Completed, driven.State);
        Assert.True(retry.IsSuccess);
        Assert.Equal(first.Value, retry.Value);
        Assert.Single(facts.OfType<IdentityRecoveryChallengeClaimed>());
    }

    [Fact]
    public async Task ShouldReplayTheAcknowledgmentGivenRetryWithAnyTokenOnceClaimed()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challengeId = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challengeId);
        var first = await host.CompleteAsync(account, challengeId, token);

        // Act
        var retry = await host.CompleteAsync(account, challengeId, new string('f', 64));

        // Assert
        Assert.True(first.IsSuccess);
        Assert.Equal(first.Value, retry.Value);
    }

    [Theory]
    [InlineData("old-identity")]
    [InlineData("replacement-subject")]
    public async Task ShouldConflictGivenChangedIntentUnderTheSameChallengeIdentity(string change)
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challengeId = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challengeId);
        await host.CompleteAsync(account, challengeId, token);

        // Act
        var changed = change == "old-identity"
            ? await host.CompleteAsync(account, challengeId, token, oldIdentityId: Uuid.CreateVersion4())
            : await host.CompleteAsync(account, challengeId, token, subject: "attacker-subject");
        var facts = await host.FactsAsync(new EmailAddress(account.Email).Stream);

        // Assert
        Assert.False(changed.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error.Kind);
        Assert.Single(facts.OfType<IdentityRecoveryChallengeClaimed>());
        Assert.False((await host.IdentityAsync(UserIdentity.GetIdentityId(IdentityRecoveryHost.NewProvider,
            "attacker-subject"))).IsRegistered);
    }

    [Fact]
    public async Task ShouldRejectInvalidProofsGivenWrongTokenOrForeignOldIdentity()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var other = await host.SeedAccountAsync("other@example.com", "other-subject");
        var challengeId = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challengeId);

        // Act
        var wrongToken = await host.CompleteAsync(account, challengeId, new string('a', 64));
        var foreign = await host.CompleteAsync(account, challengeId, token, oldIdentityId: other.OldIdentityId);
        var anonymous = await new IdentityRecoveryHandlerProbe(host).CompleteAnonymousAsync(account, challengeId, token);

        // Assert
        Assert.False(wrongToken.IsSuccess);
        Assert.False(foreign.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, foreign.Error.Kind);
        Assert.False(anonymous.IsSuccess);
        Assert.Empty((await host.FactsAsync(new EmailAddress(account.Email).Stream))
            .OfType<IdentityRecoveryChallengeClaimed>());
    }

    [Fact]
    public async Task ShouldKeepBearerTokenOutOfEveryFrozenFactGivenClaim()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challengeId = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challengeId);
        await host.CompleteAsync(account, challengeId, token);
        await host.DriveAsync(account);

        // Act
        var persisted = new StringBuilder();
        foreach (var stream in new[]
                 {
                     new EmailAddress(account.Email).Stream, new IdentityRecovery(challengeId).Stream,
                     new UserIdentity(account.OldIdentityId).Stream,
                 })
            foreach (var fact in await host.FactsAsync(stream))
                persisted.Append(JsonSerializer.Serialize(fact, fact.GetType(), ComplianceCoreJsonMetadata.Default.Options));
        var claimed = (IdentityRecoveryChallengeClaimed)(await host.ClaimRecordAsync(account)).Event;
        foreach (var reference in new[] { claimed.Intent, claimed.VerifiedEmailProof, claimed.VerifiedReplacementProof })
            persisted.Append(Encoding.UTF8.GetString((await host.Content.ReadVerifiedAsync("bdgrz", reference, TestContext.Current.CancellationToken)).Span));

        // Assert
        Assert.DoesNotContain(token, persisted.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldRejectStaleIdentityDirectoryGivenMinimumProjectionRevision()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challengeId = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challengeId);
        var handler = new GetIdentityRecoveryOptionsHandler(host.Reader,
            new TestIdentityDirectoryReader([new UserIdentityDirectoryEntry(account.UserId, account.OldIdentityId,
                IdentityRecoveryHost.OldProvider, IsRevoked: false)]),
            new CaughtUpIdentityDirectory(), TimeProvider.System);

        // Act
        var result = await handler.HandleAsync(new RequestContext<GetIdentityRecoveryOptions>(
            new GetIdentityRecoveryOptions(account.Email, challengeId, token, MinimumProjectionRevision: 2),
            IdentityRecoveryHost.ProviderActor(IdentityRecoveryHost.NewProvider, "new-subject")), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error.Kind);
        Assert.True(result.Error.IsTransient);
    }

    sealed class IdentityRecoveryHandlerProbe(IdentityRecoveryHost host)
    {
        public async Task<Result<OperationAcceptedResponse>> CompleteAnonymousAsync(IdentityRecoveryHost.Account account,
            Uuid challengeId, string token)
        {
            var handler = new CompleteIdentityRecoveryHandler(
                new NativeOperationExecutor(host.Reader, host.Provider.GetRequiredService<IAggregateExecutor>(),
                    host.Content), host.Reader, host.Content, TimeProvider.System);
            return await handler.HandleAsync(new RequestContext<CompleteIdentityRecovery>(
                new CompleteIdentityRecovery(account.Email, challengeId, token, account.OldIdentityId),
                new ClaimsPrincipal(new ClaimsIdentity())), CancellationToken.None);
        }
    }

    sealed class TestIdentityDirectoryReader(IReadOnlyList<UserIdentityDirectoryEntry> identities)
        : IUserIdentityDirectoryReader
    {
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(CancellationToken ct = default) =>
            ValueTask.FromResult(ProjectionCheckpoint.Start);

        public ValueTask<UserIdentityDirectoryPage> ListAsync(Uuid userId, int limit,
            string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new UserIdentityDirectoryPage(1,
                new Page<UserIdentityDirectoryEntry>(identities
                    .Where(identity => identity.UserId == userId && !identity.IsRevoked)
                    .Take(limit).ToImmutableArray(), null)));
    }

    sealed class CaughtUpIdentityDirectory : IUserIdentityDirectoryReadConsistency
    {
        public ValueTask<Result> EnsureCaughtUpAsync(CancellationToken ct) =>
            ValueTask.FromResult(Result.Success);
    }
}

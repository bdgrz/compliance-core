using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.History;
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
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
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
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Readers;
namespace Badger.Tests.Features.UserIdentities.Tests;

public sealed class IdentityOwnerHistoryTests
{
    [Fact]
    public async Task ShouldExposeEveryHistoricalClaimAndFenceGivenCompactCurrentAndSelectedOwners()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challenges = new List<Uuid>();
        var original = account.OldIdentityId;
        for (var index = 0; index < 8; index++)
        {
            var challenge = Uuid.CreateVersion4();
            challenges.Add(challenge);
            var subject = $"historical-replacement-{index}";
            var token = await host.StartedAsync(account, challenge);
            Assert.True((await host.CompleteAsync(account, challenge, token, subject: subject)).IsSuccess);
            Assert.Equal(ProcessState.Completed, (await host.DriveAsync(account, challengeId: challenge)).State);
            account = account with { OldIdentityId = UserIdentity.GetIdentityId(IdentityRecoveryHost.NewProvider, subject) };
        }

        // Act
        var selected = await host.AddressAsync(selectedChallengeId: challenges[0]);
        var addressHistory = await EmailAddressHistory.ReadAsync(host.Events, selected, TestContext.Current.CancellationToken);
        var identity = await host.IdentityAsync(original, challenges[0]);
        var identityHistory = await UserIdentityHistory.ReadAsync(host.Events, identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(challenges, addressHistory.Claims.Keys);
        Assert.Equal(challenges.Count, addressHistory.CompletedRecoveries.Count);
        Assert.All(challenges, id => Assert.Contains(id, addressHistory.CompletedRecoveries));
        Assert.Equal(addressHistory.Claims[challenges[0]], selected.ClaimOf(challenges[0]));
        Assert.True(selected.IsRecoveryChallengeCompleted(challenges[0]));
        Assert.Contains(challenges[0], identityHistory.SettledChallenges);
        Assert.True(identity.IsSettledFor(challenges[0]));
        Assert.Empty(identityHistory.Protections);
    }

    [Theory]
    [InlineData("identity", "payload")]
    [InlineData("address", "payload")]
    [InlineData("identity", "metadata")]
    [InlineData("address", "metadata")]
    public async Task ShouldRejectUnselectedHistoricalPayloadChangeGivenDefaultReaderFinalizesCompleteActualPrefix(string ownerKind, string change)
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var challenge = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challenge);
        Assert.True((await host.CompleteAsync(account, challenge, token)).IsSuccess);
        Assert.Equal(ProcessState.Completed, (await host.DriveAsync(account, challengeId: challenge)).State);
        var owner = ownerKind == "identity" ? (Aggregate)new UserIdentity(account.OldIdentityId) : new EmailAddress(account.Email);
        var reader = new IdentityOwnerAggregateReader(host.Reader, new ChangedHistory(host.Events, owner.Stream, change));

        // Act
        var rejected = await Assert.ThrowsAsync<ImmutableContentIntegrityException>(async () =>
            await reader.HydrateAsync(owner, TestContext.Current.CancellationToken));

        // Assert
        Assert.NotNull(rejected);
        Assert.True(owner.CommittedStreamPosition > 0);
    }

    [Theory]
    [InlineData("offset", false)]
    [InlineData("missing", true)]
    public async Task ShouldDistinguishMissingPrefixFromCorruptPhysicalPrefixGivenInstalledIdentityReader(string change, bool missing)
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var owner = new UserIdentity(account.OldIdentityId);
        var reader = new IdentityOwnerAggregateReader(host.Reader, new ChangedHistory(host.Events, owner.Stream, change));

        // Act
        var error = await Assert.ThrowsAnyAsync<ImmutableContentIntegrityException>(async () =>
            await reader.HydrateAsync(owner, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(missing, error is ImmutableContentUnavailableException);
        Assert.Equal(1UL, owner.Version);
        Assert.Equal(1UL, owner.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldRequireExplicitHistoricalSelectionGivenCurrentAddressAndIdentityReaders()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        var first = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, first);
        Assert.True((await host.CompleteAsync(account, first, token)).IsSuccess);
        Assert.Equal(ProcessState.Completed, (await host.DriveAsync(account, challengeId: first)).State);
        var second = Uuid.CreateVersion4();
        await host.StartedAsync(account, second);
        var address = await host.AddressAsync();
        var identity = await host.IdentityAsync(account.OldIdentityId);

        // Act
        var unknownClaim = Assert.Throws<InvalidOperationException>(() => address.ClaimOf(first));
        var unknownCompletion = Assert.Throws<InvalidOperationException>(() => address.IsRecoveryChallengeCompleted(first));
        var unknownSettlement = Assert.Throws<InvalidOperationException>(() => identity.IsSettledFor(first));

        // Assert
        Assert.NotNull(unknownClaim);
        Assert.NotNull(unknownCompletion);
        Assert.NotNull(unknownSettlement);
        Assert.Equal(second, address.CurrentRecoveryChallengeId);
        Assert.False(address.IsRecoveryCompleted);
    }

    sealed class ChangedHistory(IDomainEventReader inner, EventStreamAddress selected, string change) : IDomainEventReader
    {
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            CancellationToken ct = default) => inner.ReadAsync(pattern, cursor, ct);

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong from,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(stream, from, ct))
            {
                if (stream == selected && change == "missing")
                    yield break;
                if (stream == selected && change == "offset")
                {
                    yield return record with { ResourceOffset = record.ResourceOffset + 1 };
                    continue;
                }
                var changed = stream == selected && change is "payload" or "metadata" ? record.Event switch
                {
                    RecoveryIdentityProtectionSettled value => change == "payload" ? value with { Intent = Other(value.Intent) } : value with { },
                    IdentityRecoveryChallengeClaimed value => change == "payload" ? value with { VerifiedEmailProof = Other(value.VerifiedEmailProof) } : value with { },
                    _ => record.Event,
                } : record.Event;
                if (!ReferenceEquals(changed, record.Event))
                    changed.AttachMetadata(change == "metadata"
                        ? record.Event.Metadata with { CausationId = Uuid.CreateVersion4() }
                        : record.Event.Metadata);
                yield return record with { Event = changed };
            }
        }

        static ImmutableContentRef Other(ImmutableContentRef reference) => reference with { Sha256 = new string('0', 64) };
    }
}

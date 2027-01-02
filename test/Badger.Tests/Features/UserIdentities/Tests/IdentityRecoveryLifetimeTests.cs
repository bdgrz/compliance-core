using System.Collections;
using System.Reflection;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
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
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Tests.Features.UserIdentities.Tests;

public sealed class IdentityRecoveryLifetimeTests
{
    [Fact]
    public async Task ShouldKeepIdentityAuthorityBoundedAndFenceEarliestProtectionGivenManyRealRejectedRecoveries()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        IRequest<ReceiverOutcome>? earliestProtection = null;
        Uuid earliest = default;
        for (var index = 0; index < 16; index++)
        {
            var challenge = Uuid.CreateVersion4();
            var subject = $"occupied-{index}";
            var token = await host.StartedAsync(account, challenge);
            Assert.True((await host.CompleteAsync(account, challenge, token, subject: subject)).IsSuccess);
            var process = await host.PrepareProcessAsync(account, challenge);
            var materialized = Assert.IsType<ReceiverOutcome.Applied>((await host.SendAsync(await host.CommandAsync(process,
                IdentityRecoveryReceivers.MaterializeIdentityRecoveryPreparation))).Value);
            process = process with
            {
                Facts = new Dictionary<string, NativeFactReference>(process.Facts)
                {
                    [ProcessRecord.FactKey(IdentityRecoveryReceivers.MaterializeIdentityRecoveryPreparation, null)] = materialized.Fact,
                },
            };
            if (index == 0)
            {
                earliest = challenge;
                earliestProtection = await host.CommandAsync(process, IdentityRecoveryReceivers.ProtectRecoveryIdentity,
                    account.OldIdentityId.ToString());
            }
            await host.RegisterElsewhereAsync(IdentityRecoveryHost.NewProvider, subject);
            Assert.Equal(ProcessState.Aborted, (await host.DriveAsync(account, challengeId: challenge)).State);
            host.Clock.Advance(TimeSpan.FromMinutes(16));
        }

        // Act
        var delayed = await host.SendAsync(earliestProtection!);
        var identity = await host.IdentityAsync(account.OldIdentityId, earliest);
        var facts = await host.FactsAsync(identity.Stream);

        // Assert
        Assert.True(delayed.IsSuccess, delayed.Error?.Message);
        Assert.True(delayed.Value is ReceiverOutcome.Replayed or ReceiverOutcome.Superseded);
        Assert.True(identity.IsSettledFor(earliest));
        Assert.False(identity.IsProtectedFor(earliest));
        Assert.False(identity.IsRevoked);
        Assert.Equal(16, facts.OfType<RecoveryIdentityProtectionSettled>().Count());
        Assert.DoesNotContain(facts, fact => fact is UserIdentityRevoked);
        AssertBounded(identity);
    }

    [Fact]
    public async Task ShouldKeepAddressAuthorityBoundedAndHistoricalNoticeIndependentGivenManyRealSuccessfulRecoveries()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var account = await host.SeedAccountAsync();
        ProcessRecord? earliestProcess = null;
        Uuid earliest = default;
        Uuid earliestOld = default;
        Uuid earliestReplacement = default;
        for (var index = 0; index < 16; index++)
        {
            var challenge = Uuid.CreateVersion4();
            var subject = $"replacement-{index}";
            var token = await host.StartedAsync(account, challenge);
            Assert.True((await host.CompleteAsync(account, challenge, token, subject: subject)).IsSuccess);
            var process = await host.DriveAsync(account, challengeId: challenge);
            Assert.Equal(ProcessState.Completed, process.State);
            var replacement = UserIdentity.GetIdentityId(IdentityRecoveryHost.NewProvider, subject);
            if (index == 0)
            {
                earliest = challenge;
                earliestProcess = process;
                earliestOld = account.OldIdentityId;
                earliestReplacement = replacement;
            }
            account = account with { OldIdentityId = replacement };
        }
        var current = Uuid.CreateVersion4();
        await host.StartedAsync(account, current);

        // Act
        var completion = await host.SendAsync(await host.CommandAsync(earliestProcess!,
            IdentityRecoveryReceivers.CompleteEmailRecoveryChallenge, earliestProcess!.Targets[0]));
        var notice = await host.SendAsync(await host.CommandAsync(earliestProcess!,
            IdentityRecoveryReceivers.SendIdentityRecoveryNotice, earliestProcess!.Targets[0]));
        var address = await host.AddressAsync(selectedChallengeId: earliest);
        var historical = address.ClaimOf(earliest);
        var facts = await host.FactsAsync(address.Stream);

        // Assert
        Assert.IsType<ReceiverOutcome.Replayed>(completion.Value);
        Assert.IsType<ReceiverOutcome.Performed>(notice.Value);
        Assert.NotNull(historical);
        Assert.Equal(earliestOld, historical.OldIdentityId);
        Assert.Equal(earliestReplacement, historical.ReplacementIdentityId);
        Assert.True(address.IsRecoveryChallengeCompleted(earliest));
        Assert.Equal(current, address.CurrentRecoveryChallengeId);
        Assert.False(address.IsRecoveryCompleted);
        Assert.False(address.IsRecoveryChallengeCompleted(current));
        Assert.Equal(16, host.Delivery.Notices.Count);
        Assert.Single(host.Delivery.Notices, sent => sent == (earliest, account.UserId, account.Email));
        Assert.Equal(16, facts.OfType<IdentityRecoveryChallengeClaimed>().Count());
        Assert.Equal(16, facts.OfType<IdentityRecoveryChallengeCompleted>().Count());
        AssertBounded(address);
    }

    [Theory]
    [InlineData("source", true)]
    [InlineData("intent", true)]
    [InlineData("corrupt_source", false)]
    [InlineData("corrupt_intent", false)]
    public async Task ShouldClassifyExpectedDependencyFailureGivenRealRecoveryPreparation(string unavailable, bool transient)
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var request = await PreparationAsync(host);
        var support = Support(host, unavailable, request.Intent);

        // Act
        var result = await new MaterializeIdentityRecoveryPreparationHandler(support).HandleAsync(
            new RequestContext<MaterializeIdentityRecoveryPreparation>(request, RequestActor.System), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error.Kind);
        Assert.Equal(transient, result.Error.IsTransient);
        Assert.Equal(IdentityRecovery.Stage.None, (await host.RecoveryAsync(request.ChallengeId)).State);
    }

    [Fact]
    public async Task ShouldReplayEqualWinnerGivenPreparationIntentBecomesUnavailableAfterActualAcceptance()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var request = await PreparationAsync(host);
        var first = await host.SendAsync(request);
        var accepted = Assert.IsType<ReceiverOutcome.Applied>(first.Value);
        var support = Support(host, "intent", request.Intent);

        // Act
        var replayed = await new MaterializeIdentityRecoveryPreparationHandler(support).HandleAsync(
            new RequestContext<MaterializeIdentityRecoveryPreparation>(request, RequestActor.System), CancellationToken.None);
        var facts = await host.FactsAsync(new IdentityRecovery(request.ChallengeId).Stream);

        // Assert
        Assert.True(replayed.IsSuccess, replayed.Error?.Message);
        Assert.Equal(accepted.Fact, Assert.IsType<ReceiverOutcome.Replayed>(replayed.Value).Fact);
        Assert.Single(facts.OfType<IdentityRecoveryPrepared>());
    }

    [Fact]
    public async Task ShouldObserveCancellationGivenRealRecoveryPreparationDependencyCancels()
    {
        // Arrange
        await using var host = new IdentityRecoveryHost();
        var request = await PreparationAsync(host);
        using var cancelled = new CancellationTokenSource();
        var support = new IdentityRecoveryReceiverSupport(
            new InterruptedSource(host.Provider.GetRequiredService<ISourceFactResolver>(), cancelled), host.Content,
            host.Provider.GetRequiredService<IAggregateExecutor>(), host.Reader);

        // Act
        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new MaterializeIdentityRecoveryPreparationHandler(support).HandleAsync(
                new RequestContext<MaterializeIdentityRecoveryPreparation>(request, RequestActor.System), cancelled.Token));

        // Assert
        Assert.True(cancelled.IsCancellationRequested);
        Assert.Equal(cancelled.Token, exception.CancellationToken);
        Assert.Equal(IdentityRecovery.Stage.None, (await host.RecoveryAsync(request.ChallengeId)).State);
    }

    static async Task<MaterializeIdentityRecoveryPreparation> PreparationAsync(IdentityRecoveryHost host)
    {
        var account = await host.SeedAccountAsync();
        var challenge = Uuid.CreateVersion4();
        var token = await host.StartedAsync(account, challenge);
        Assert.True((await host.CompleteAsync(account, challenge, token)).IsSuccess);
        return Assert.IsType<MaterializeIdentityRecoveryPreparation>(await host.CommandAsync(
            await host.PrepareProcessAsync(account, challenge), IdentityRecoveryReceivers.MaterializeIdentityRecoveryPreparation));
    }

    static IdentityRecoveryReceiverSupport Support(IdentityRecoveryHost host, string failure, ImmutableContentRef intent) =>
        new(new UnavailableSource(host.Provider.GetRequiredService<ISourceFactResolver>(), failure),
            new UnavailableIntent(host.Content, intent, failure), host.Provider.GetRequiredService<IAggregateExecutor>(), host.Reader);

    static void AssertBounded(Aggregate owner) => Assert.All(owner.GetType().GetFields(
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly), field =>
        Assert.False(field.GetValue(owner) is IEnumerable retained and not string && retained.Cast<object>().Skip(2).Any(),
            $"The recovery command owner retains lifetime history in {field.Name}."));

    sealed class UnavailableSource(ISourceFactResolver inner, string failure) : ISourceFactResolver
    {
        public Task<ResolvedSourceFact> ResolveAsync(EventStreamAddress stream, ulong position, CancellationToken ct = default) =>
            inner.ResolveAsync(stream, position, ct);
        public Task<VerifiedSourceProof<T>> VerifyAsync<T>(SourceFactProof<T> proof, CancellationToken ct = default) where T : DomainEvent =>
            failure switch
            {
                "source" => throw new SourceFactUnavailableException("The exact committed recovery source is not visible yet."),
                "corrupt_source" => throw new SourceFactVerificationException("The exact committed recovery source is corrupt."),
                _ => inner.VerifyAsync(proof, ct),
            };
    }

    sealed class UnavailableIntent(IImmutableContentStore inner, ImmutableContentRef selected, string failure) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, id, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default) =>
            reference == selected && failure == "intent"
                ? throw new ImmutableContentUnavailableException("The exact admitted recovery intent is not visible yet.")
                : reference == selected && failure == "corrupt_intent"
                    ? throw new ImmutableContentIntegrityException("The admitted recovery intent is corrupt.")
                    : inner.ReadVerifiedAsync(realm, reference, ct);
    }

    sealed class InterruptedSource(ISourceFactResolver inner, CancellationTokenSource cancelled) : ISourceFactResolver
    {
        public Task<ResolvedSourceFact> ResolveAsync(EventStreamAddress stream, ulong position, CancellationToken ct = default) =>
            inner.ResolveAsync(stream, position, ct);
        public Task<VerifiedSourceProof<T>> VerifyAsync<T>(SourceFactProof<T> proof, CancellationToken ct = default) where T : DomainEvent
        {
            cancelled.Cancel();
            ct.ThrowIfCancellationRequested();
            return inner.VerifyAsync(proof, ct);
        }
    }
}

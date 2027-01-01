using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Examinations.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Services;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Events;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Providers.Tests;

public sealed class ProviderGapCapturedProofTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRejectCapturedWrongRiskOrPhysicalTupleGivenCoherentNativeGapAdmission(bool anotherRisk)
    {
        // Arrange
        await using var host = await ProviderAssuranceHost.CreateAsync();
        var registration = await host.RecordGapAsync();
        var risk = await host.AcceptRiskAsync();
        var other = anotherRisk ? await host.AcceptRiskAsync() : risk;
        var gap = await host.GapAsync(registration.GapId);
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var source = await services.GetRequiredService<RiskEvaluationReader>().ReadAsync(host.Tenant,
            ProviderAssuranceHost.ProgramId, other.RiskId, TestContext.Current.CancellationToken);
        var (proof, _, _) = await SourceFactProofs.BuildAsync<RiskAccepted>(services.GetRequiredService<ISourceFactResolver>(),
            host.Content, host.Tenant.ToString(), NativeFactReference.Of(source.Stream, source.AcceptanceFact(other.AcceptanceId)!), TestContext.Current.CancellationToken);
        if (!anotherRisk)
            proof = proof with { GlobalPosition = proof.GlobalPosition + 1 };
        var request = new LinkProviderCoverageGapRiskAcceptance(Uuid.CreateVersion4(), host.Tenant,
            ProviderAssuranceHost.ProgramId, host.ProviderId, gap.GapId, gap.Revision, risk.RiskId, risk.AcceptanceId);
        var now = DateTimeOffset.UtcNow;
        var actor = ActorReference.ForMember(RbacIds.Member(host.Tenant, host.User), "Gap operator");
        var pair = ProviderAssuranceGap.PairEpisode(request.RiskId, request.AcceptanceId);
        var operation = gap.Provenance(request.CommandId, nameof(LinkProviderCoverageGapRiskAcceptance), actor,
            pair, (ulong)gap.Revision, AuthoredIntentDigest.Compute(request), now);
        var header = new DurableIntentHeader(request.CommandId, gap.Stream, gap.Stream, gap.Stream, actor, pair,
            (ulong)gap.Revision, operation.AuthoredIntentSha256, now);
        var recorded = await host.Content.ReadJsonAsync<ProviderCoverageGapContent>(host.Tenant.ToString(), gap.Recorded!.ContentContent, TestContext.Current.CancellationToken);
        var reference = await ProviderAssuranceContent.WriteAsync(host.Content, host.Tenant, ProviderRiskLinkIntent.Schema,
            new ProviderRiskLinkIntent(header, request.CommandId, host.ProviderId, gap.GapId, (ulong)gap.Revision + 1,
                request.ProgramId, request.RiskId, request.AcceptanceId, proof, risk.ExpiresAt,
                (ulong)gap.Recorded.ProviderRevision, recorded.ServiceId, now), CancellationToken.None);
        var acknowledgment = await ProviderAssuranceContent.AcceptedAsync(host.Content, host.Tenant, request.CommandId,
            now, CancellationToken.None);
        var frozen = await FirstResponses.FreezeAsync(host.Content, host.Tenant.ToString(), acknowledgment, TestContext.Current.CancellationToken);
        var admitted = await services.GetRequiredService<IAggregateExecutor>().ExecuteAsync(new ProviderAssuranceGap(
                host.Tenant, host.ProviderId, gap.GapId, request.CommandId, selectedPair: pair), owner =>
                AggregateOutcome.Commit(owner.AdmitLink(operation, gap.Revision, request.RiskId, request.AcceptanceId, reference, frozen)),
            new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        Assert.True(admitted.IsSuccess, admitted.Error?.Message);
        var root = await host.RootAsync(gap.Stream, request.CommandId);
        var frame = (ProviderCoverageGapRiskAcceptanceAdmitted)root.Event;
        var command = new MaterializeProviderRiskAcceptanceLink(Uuid.CreateVersion4(), NativeFactReference.Of(gap.Stream, frame),
            ProviderAssuranceStreams.RiskAcceptance(host.Tenant, request.CommandId), request.CommandId, frame.Generation,
            null, reference, gap.GapId, request.CommandId);

        // Act
        var result = await host.ReceiveAsync(command);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.False(result.Error!.IsTransient);
        Assert.Empty(await host.FactsAsync(command.Target));
        Assert.Equal(2, (await host.FactsAsync(gap.Stream)).Count);
    }
}

using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.Providers.Tests;

public sealed class ProviderGapAcceptedRetryTests
{
    [Fact]
    public async Task ShouldReplayOriginalAcceptanceAndRequireCurrentAuthorityGivenUnavailablePreparationBodies()
    {
        // Arrange
        var content = new PreparationFailure(new FitzKvImmutableContentStore(new InMemoryKvClient()));
        await using var host = await ProviderAssuranceHost.CreateAsync(content);
        var gap = await host.RecordGapAsync();
        var risk = await host.AcceptRiskAsync();
        var request = new LinkProviderCoverageGapRiskAcceptance(Uuid.CreateVersion4(), host.Tenant,
            ProviderAssuranceHost.ProgramId, host.ProviderId, gap.GapId, 1, risk.RiskId, risk.AcceptanceId);
        var first = await host.SendAsync(request);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var before = await host.FactsAsync(ProviderAssuranceStreams.Gap(host.Tenant, host.ProviderId, gap.GapId));
        content.Block = true;

        // Act
        var retry = await host.SendAsync(request);
        host.Permissions.Allowed = false;
        var denied = await host.SendAsync(request);
        var after = await host.FactsAsync(ProviderAssuranceStreams.Gap(host.Tenant, host.ProviderId, gap.GapId));

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(first.Value, retry.Value);
        Assert.Equal(RequestErrorKind.Forbidden, denied.Error?.Kind);
        Assert.Equal(0, content.BlockedReads);
        Assert.Equal(before.Count, after.Count);
        Assert.Single(after.OfType<ProviderCoverageGapRiskAcceptanceAdmitted>());
    }

    sealed class PreparationFailure(IImmutableContentStore inner) : IImmutableContentStore
    {
        public bool Block { get; set; }
        public int BlockedReads { get; private set; }

        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);

        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            if (Block && reference.Schema is ProviderAssuranceContent.GapRecordedSchema or ProviderRiskLinkIntent.Schema)
            {
                BlockedReads++;
                throw new ImmutableContentUnavailableException("The original gap preparation bodies are unavailable.");
            }
            return inner.ReadVerifiedAsync(realm, reference, ct);
        }
    }
}

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Models;
using Badger.Features.Artifacts.Persistence;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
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
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Examinations.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Examinations.Tests;

public sealed class FindingTypeIBaselineSourceContributorTests
{
    [Fact]
    public async Task ShouldCaptureFindingWithItsActionHistoryGivenFactsInsideCutoff()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await FindingTests.RaiseWithCompletedActionAsync(fixture);
        var contributor = Contributor(fixture);

        // Act
        var result = await contributor.ReadAsync(Engagement(fixture, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)),
            new TypeIBaselineSourceReadContext(fixture.LeadMemberId, []), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("findings", result.Value.Family);
        var source = Assert.Single(result.Value.Sources);
        Assert.Equal("finding", source.Kind);
        Assert.Equal(finding.FindingId, source.RecordId);
        Assert.Equal(3, source.Revision);
        Assert.Equal(Uuid.CreateVersion5(finding.FindingId, "finding_v1:3"), source.VersionId);
        Assert.Matches("^[0-9a-f]{64}$", source.ContentSha256);
    }

    [Fact]
    public async Task ShouldChangeDigestGivenLaterFactInsideCutoff()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var contributor = Contributor(fixture);
        var engagement = Engagement(fixture, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1));
        var before = await contributor.ReadAsync(engagement, new TypeIBaselineSourceReadContext(fixture.LeadMemberId, []),
            CancellationToken.None);

        // Act
        await fixture.AsAsync(fixture.LeadUserId, new ReviseFindingAnalysis(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, finding.FindingId, 1, "Escalated.", "moderate", []));
        var after = await contributor.ReadAsync(engagement, new TypeIBaselineSourceReadContext(fixture.LeadMemberId, []),
            CancellationToken.None);
        var again = await contributor.ReadAsync(engagement, new TypeIBaselineSourceReadContext(fixture.LeadMemberId, []),
            CancellationToken.None);

        // Assert
        Assert.Equal(1, Assert.Single(before.Value.Sources).Revision);
        var revised = Assert.Single(after.Value.Sources);
        Assert.Equal(2, revised.Revision);
        Assert.NotEqual(Assert.Single(before.Value.Sources).ContentSha256, revised.ContentSha256);
        Assert.Equal(revised.ContentSha256, Assert.Single(again.Value.Sources).ContentSha256);
    }

    [Fact]
    public async Task ShouldExcludeFindingGivenEnvelopeRecordedAfterCutoff()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var contributor = Contributor(fixture);

        // Act
        var result = await contributor.ReadAsync(Engagement(fixture, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2)),
            new TypeIBaselineSourceReadContext(fixture.LeadMemberId, []), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Empty(result.Value.Sources);
    }

    [Fact]
    public async Task ShouldArchiveExactFindingActionAndEvidenceBytesGivenProductionSourcePublication()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await FindingTests.RaiseWithCompletedActionAsync(fixture);
        var directory = Directory.CreateTempSubdirectory("bdgrz-finding-source-archive-").FullName;
        try
        {
            var content = fixture.Provider.GetRequiredService<IImmutableContentStore>();
            var artifacts = new LocalArtifactContentStore(new ArtifactContentStoreOptions(directory, null,
                ArtifactContentLimits.MaxContentLength), TimeProvider.System);
            var publisher = new PublishedTypeIBaselinePreviewReader(
                new TypeIBaselinePreviewReader([Contributor(fixture)]), artifacts, content);
            var preview = await publisher.ReadAsync(Engagement(fixture, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)), TestContext.Current.CancellationToken);
            Assert.True(preview.IsSuccess, preview.Error?.Message);
            var source = Assert.Single(preview.Value.Sources);
            Assert.NotNull(source.Content);
            var selected = new AuditPackageSelectionEntry("findings", "F-01", source.Kind, source.RecordId,
                source.Revision, source.Content.FileExtension, source.ContentSha256, source.Content.Bytes,
                "product_calculated", source.VersionId, source.Content);
            var manifest = new AuditPackageManifestView(fixture.TenantId, fixture.ProgramId, Uuid.CreateVersion4(),
                Uuid.CreateVersion4(), 1, Uuid.CreateVersion4(), preview.Value.ContentSha256, [finding.FindingId],
                [new AuditPackageManifestEntryView(selected, "findings/F-01." + selected.Extension)],
                new string('a', 64), DateTimeOffset.UtcNow);

            // Act
            var built = await new AuditPackageArchiveBuilder(artifacts).BuildAsync(fixture.TenantId, manifest,
                CancellationToken.None);
            Assert.True(built.IsSuccess, built.Error?.Message);
            await using var stored = await artifacts.OpenVerifiedAsync(new ArtifactContentReference(fixture.TenantId,
                built.Value.ArchiveSha256!, built.Value.ArchiveBytes!.Value), TestContext.Current.CancellationToken);
            using var zip = new ZipArchive(stored!, ZipArchiveMode.Read);
            var entry = Assert.Single(zip.Entries);
            await using var payload = entry.Open();
            using var envelope = await JsonDocument.ParseAsync(payload, cancellationToken: TestContext.Current.CancellationToken);
            var proof = Convert.FromBase64String(envelope.RootElement.GetProperty("source_base64").GetString()!);
            var recovered = new List<string>();
            foreach (var blob in envelope.RootElement.GetProperty("content_blobs").EnumerateArray())
            {
                var reference = blob.GetProperty("reference").Deserialize(ComplianceCoreJsonContext.Default.ImmutableContentRef)!;
                var bytes = Convert.FromBase64String(blob.GetProperty("base64").GetString()!);
                Assert.Equal(reference.Bytes, bytes.LongLength);
                Assert.Equal(reference.Sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
                Assert.Equal((await content.ReadVerifiedAsync(fixture.TenantId.ToString(), reference, TestContext.Current.CancellationToken)).ToArray(), bytes);
                recovered.Add(Encoding.UTF8.GetString(bytes));
            }

            // Assert
            Assert.Equal(source.ContentSha256, Convert.ToHexStringLower(SHA256.HashData(proof)));
            Assert.StartsWith("bdgrz.snapshot.source.finding.v1\0", Encoding.UTF8.GetString(proof), StringComparison.Ordinal);
            Assert.Equal(source.ContentSha256, envelope.RootElement.GetProperty("logical_content_sha256").GetString());
            Assert.Equal("application/vnd.bdgrz.finding-snapshot-source.v1+json", source.Content.MediaType);
            Assert.Equal(source.Content.Bytes, entry.Length);
            Assert.Contains(recovered, body => body.Contains("Remove stale VPN accounts.", StringComparison.Ordinal));
            Assert.Contains(recovered, body => body.Contains("Removal ticket", StringComparison.Ordinal));
            Assert.Contains(recovered, body => body.Contains(fixture.ControlId.ToString(), StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldClassifyUnverifiableFindingBusinessBytesGivenSelectedSourceFact(bool unavailable)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        using var scope = fixture.Provider.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var owner = await reader.HydrateAsync(new FindingAggregate(fixture.TenantId, fixture.ProgramId, finding.FindingId), TestContext.Current.CancellationToken);
        var contributor = new FindingTypeIBaselineSourceContributor(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(),
            reader, new UnverifiableFindingContent(fixture.Content, owner.Raised!.LinksManifest, unavailable));

        // Act
        var outcome = await contributor.ReadAsync(Engagement(fixture, fixture.Today.AddDays(1)), CancellationToken.None);

        // Assert
        Assert.False(outcome.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, outcome.Error?.Kind);
        Assert.Equal(unavailable, outcome.Error!.IsTransient);
    }

    [Fact]
    public async Task ShouldIgnoreUnselectedBusinessContentGivenFindingRecordedAfterCutoff()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        using var scope = fixture.Provider.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var owner = await reader.HydrateAsync(new FindingAggregate(fixture.TenantId, fixture.ProgramId, finding.FindingId), TestContext.Current.CancellationToken);
        var contributor = new FindingTypeIBaselineSourceContributor(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(),
            reader, new UnverifiableFindingContent(fixture.Content, owner.Raised!.LinksManifest, false));

        // Act
        var outcome = await contributor.ReadAsync(Engagement(fixture, fixture.Today.AddDays(-2)), CancellationToken.None);

        // Assert
        Assert.True(outcome.IsSuccess, outcome.Error?.Message);
        Assert.Empty(outcome.Value.Sources);
    }

    sealed class UnverifiableFindingContent(IImmutableContentStore inner, ImmutableContentRef selected,
        bool unavailable) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => reference.ContentId == selected.ContentId
            ? throw (unavailable ? new ImmutableContentUnavailableException("The finding source bytes are unavailable.")
                : new ImmutableContentIntegrityException("The finding source bytes cannot be verified."))
            : inner.ReadVerifiedAsync(realm, reference, ct);
    }

    static FindingTypeIBaselineSourceContributor Contributor(OperationsFixture fixture)
    {
        var scope = fixture.Provider.CreateScope();
        return new FindingTypeIBaselineSourceContributor(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(),
            scope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            scope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
    }

    static ExaminationEngagementView Engagement(OperationsFixture fixture, DateOnly typeIDate) => new(fixture.TenantId,
        fixture.ProgramId, Uuid.CreateVersion4(), "type_i", "Audit Firm", typeIDate, null, ["security"],
        Uuid.CreateVersion4(), [], "draft", 1,
        new DateTimeOffset(typeIDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc)), fixture.LeadMemberId, "Examiner");
}
